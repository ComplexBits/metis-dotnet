# Builds METIS and GKlib into one self-contained shared library for the
# metis-dotnet NuGet package: metis.dll, libmetis.so or libmetis.dylib.
#
# GKlib is built with its own CMake project as a static archive and linked in,
# so only the GKlib objects METIS actually uses end up in the library.
# METIS's own CMake project is not used: its conf/gkbuild.cmake adds
# -march=native (the binary would only run on CPUs like the build machine's)
# and it expects GKlib to be installed first. This file compiles the same
# libmetis sources with portable flags and exports only the METIS_* API.

cmake_minimum_required(VERSION 3.18)

# Link the C runtime statically on Windows so metis.dll needs no VC++ redist.
# The policy default makes GKlib's older cmake_minimum_required honour it too.
set(CMAKE_POLICY_DEFAULT_CMP0091 NEW)
set(CMAKE_MSVC_RUNTIME_LIBRARY "MultiThreaded$<$<CONFIG:Debug>:Debug>")

project(metis_native LANGUAGES C)

set(METIS_SOURCE_DIR "${CMAKE_CURRENT_SOURCE_DIR}/external/METIS"
    CACHE PATH "METIS source tree (KarypisLab/METIS)")
set(GKLIB_SOURCE_DIR "${CMAKE_CURRENT_SOURCE_DIR}/external/GKlib"
    CACHE PATH "GKlib source tree (KarypisLab/GKlib)")
# The widths must match the integer and float types the .NET bindings use.
set(METIS_IDX_WIDTH 32 CACHE STRING "Width in bits of METIS idx_t (32 or 64)")
set(METIS_REAL_WIDTH 32 CACHE STRING "Width in bits of METIS real_t (32 or 64)")
option(METIS_BUILD_TESTS "Build the native smoke test" ON)

foreach(_var IN ITEMS METIS_IDX_WIDTH METIS_REAL_WIDTH)
  if(NOT "${${_var}}" MATCHES "^(32|64)$")
    message(FATAL_ERROR "${_var} must be 32 or 64, got '${${_var}}'")
  endif()
endforeach()

foreach(_file IN ITEMS "${METIS_SOURCE_DIR}/include/metis.h" "${GKLIB_SOURCE_DIR}/CMakeLists.txt")
  if(NOT EXISTS "${_file}")
    message(FATAL_ERROR
      "${_file} not found. Run 'git submodule update --init' or set "
      "METIS_SOURCE_DIR and GKLIB_SOURCE_DIR.")
  endif()
endforeach()

if(NOT CMAKE_BUILD_TYPE AND NOT CMAKE_CONFIGURATION_TYPES)
  set(CMAKE_BUILD_TYPE Release CACHE STRING "Build type" FORCE)
endif()

#-------------------------------------------------------------------------------
# GKlib: static, release settings, no optional features.
#-------------------------------------------------------------------------------
set(SHARED OFF CACHE BOOL "GKlib: build a shared library" FORCE)
foreach(_opt IN ITEMS ASSERT ASSERT2 DEBUG GDB GPROF GKRAND GKREGEX OPENMP PCRE)
  set(${_opt} OFF CACHE BOOL "GKlib option" FORCE)
endforeach()
add_subdirectory("${GKLIB_SOURCE_DIR}" gklib EXCLUDE_FROM_ALL)

# Thread-local stand-ins for signal(), raise(), rand() and srand(), which
# gklib_shim.h redirects GKlib and METIS to (see that file for why).
add_library(metis_gklib_shim OBJECT src/gklib_shim.c)
set_target_properties(metis_gklib_shim PROPERTIES POSITION_INDEPENDENT_CODE ON)

# One section per function, so the linker drops the GKlib functions METIS never
# calls (for example the regex code that string.c pulls in) instead of whole
# object files only.
if(MSVC)
  target_compile_options(GKlib PRIVATE /Gy)
else()
  target_compile_options(GKlib PRIVATE -ffunction-sections -fdata-sections)
endif()

#-------------------------------------------------------------------------------
# METIS shared library
#-------------------------------------------------------------------------------
file(GLOB _metis_sources CONFIGURE_DEPENDS "${METIS_SOURCE_DIR}/libmetis/*.c")
# frename.c only adds Fortran-style aliases (metis_partgraphkway_ and so on),
# which .NET never calls.
list(FILTER _metis_sources EXCLUDE REGEX "/frename\\.c$")

add_library(metis SHARED ${_metis_sources} $<TARGET_OBJECTS:metis_gklib_shim>)
set_target_properties(metis PROPERTIES
  OUTPUT_NAME metis
  C_STANDARD 99
  C_STANDARD_REQUIRED ON
  C_EXTENSIONS ON
  POSITION_INDEPENDENT_CODE ON)

# Force-include gklib_shim.h into exactly the GKlib and METIS files that call
# signal(), raise(), rand() or srand(), directly or through GKlib's
# RandomInRange() macro. The header includes <signal.h> and <stdlib.h> first,
# which is only equivalent to upstream's include order in files that do not
# set feature-test macros themselves.
if(MSVC)
  set(_force_include "/FI${CMAKE_CURRENT_SOURCE_DIR}/src/gklib_shim.h")
else()
  set(_force_include "-include;${CMAKE_CURRENT_SOURCE_DIR}/src/gklib_shim.h")
endif()
file(GLOB _gklib_sources "${GKLIB_SOURCE_DIR}/src/*.c")
foreach(_part IN ITEMS gklib metis)
  set(_users)
  foreach(_src IN LISTS _${_part}_sources)
    file(READ "${_src}" _text)
    if(_text MATCHES "(^|[^A-Za-z0-9_])(signal|raise|s?rand|RandomInRange)[ \t]*\\(")
      if(_text MATCHES "#[ \t]*define[ \t]+_(XOPEN|GNU|POSIX_C|DEFAULT|BSD)_SOURCE")
        message(FATAL_ERROR "${_src} uses signal(), raise() or rand() and sets "
          "feature-test macros, so force-including gklib_shim.h would change its "
          "headers. Review native/src/gklib_shim.h before building this upstream version.")
      endif()
      list(APPEND _users "${_src}")
    endif()
  endforeach()
  if(_part STREQUAL "gklib")
    set_source_files_properties(${_users} TARGET_DIRECTORY GKlib
      PROPERTIES COMPILE_OPTIONS "${_force_include}")
  else()
    set_source_files_properties(${_users} PROPERTIES COMPILE_OPTIONS "${_force_include}")
  endif()
  list(TRANSFORM _users REPLACE ".*/" "")
  message(STATUS "GKlib shim force-included into ${_part}: ${_users}")
endforeach()

target_include_directories(metis
  PUBLIC "${METIS_SOURCE_DIR}/include"
  PRIVATE "${METIS_SOURCE_DIR}/libmetis")

# metis.h leaves the widths undefined; upstream's Makefile prepends them to the
# header, and we pass them to everything that includes it instead.
target_compile_definitions(metis
  PUBLIC IDXTYPEWIDTH=${METIS_IDX_WIDTH} REALTYPEWIDTH=${METIS_REAL_WIDTH})

# GKlib's target already carries NDEBUG/NDEBUG2, the TLS keyword, LINUX and
# the regex/getline/execinfo feature macros; METIS needs the same ones.
target_link_libraries(metis PRIVATE GKlib::GKlib)

if(MSVC)
  # _WINDLL makes METIS_API expand to __declspec(dllexport), so exactly the
  # METIS_* functions declared in metis.h are exported from metis.dll.
  target_compile_definitions(metis PRIVATE _WINDLL _CRT_SECURE_NO_WARNINGS)
  target_compile_options(metis PRIVATE /Gy)
  # The map lets CI check which GKlib code ends up in metis.dll.
  target_link_options(metis PRIVATE /OPT:REF /OPT:ICF "/MAP:${CMAKE_CURRENT_BINARY_DIR}/metis.map")
else()
  target_compile_definitions(metis PRIVATE _FILE_OFFSET_BITS=64)
  target_compile_options(metis PRIVATE -fno-strict-aliasing)
endif()

if(CMAKE_SYSTEM_NAME STREQUAL "Linux")
  target_link_options(metis PRIVATE
    "LINKER:--version-script=${CMAKE_CURRENT_SOURCE_DIR}/exports/metis.map"
    "LINKER:--no-undefined"
    "LINKER:--gc-sections"
    "LINKER:-z,noexecstack")
  target_compile_options(metis PRIVATE -ffunction-sections -fdata-sections)
  set_property(TARGET metis APPEND PROPERTY LINK_DEPENDS "${CMAKE_CURRENT_SOURCE_DIR}/exports/metis.map")
elseif(APPLE)
  target_link_options(metis PRIVATE
    "LINKER:-exported_symbols_list,${CMAKE_CURRENT_SOURCE_DIR}/exports/metis.exp"
    "LINKER:-dead_strip")
  set_property(TARGET metis APPEND PROPERTY LINK_DEPENDS "${CMAKE_CURRENT_SOURCE_DIR}/exports/metis.exp")
endif()

# The package wants exactly one file per RID, so only the runtime part
# (the .dll, .so or .dylib) goes in the "runtime" install component.
install(TARGETS metis
  RUNTIME DESTINATION . COMPONENT runtime
  LIBRARY DESTINATION . COMPONENT runtime
  ARCHIVE DESTINATION lib COMPONENT dev)

#-------------------------------------------------------------------------------
# Smoke test
#-------------------------------------------------------------------------------
if(METIS_BUILD_TESTS)
  enable_testing()
  add_executable(metis_smoke test/smoke.c)
  target_link_libraries(metis_smoke PRIVATE metis ${CMAKE_DL_LIBS})
  target_compile_definitions(metis_smoke PRIVATE
    EXPECTED_IDX_WIDTH=${METIS_IDX_WIDTH} EXPECTED_REAL_WIDTH=${METIS_REAL_WIDTH})
  # Keep the test next to the library so Windows finds metis.dll.
  set_target_properties(metis metis_smoke PROPERTIES
    RUNTIME_OUTPUT_DIRECTORY "${CMAKE_CURRENT_BINARY_DIR}/bin"
    LIBRARY_OUTPUT_DIRECTORY "${CMAKE_CURRENT_BINARY_DIR}/bin")
  add_test(NAME metis_smoke COMMAND metis_smoke "$<TARGET_FILE:metis>")
endif()
