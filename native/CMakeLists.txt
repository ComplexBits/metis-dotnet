# Builds METIS and GKlib into self-contained shared libraries for the
# metis-dotnet NuGet package: metis with 32-bit integers and metis64 with
# 64-bit integers (metis.dll, libmetis.so or libmetis.dylib, and the same names
# with metis64).
#
# GKlib is built with its own CMake project as a static archive and linked into
# both, so only the GKlib objects METIS actually uses end up in the libraries.
# METIS's own CMake project is not used: its conf/gkbuild.cmake adds
# -march=native (the binary would only run on CPUs like the build machine's)
# and it expects GKlib to be installed first. This file compiles the same
# libmetis sources, with the bug fixes in patches/, using portable flags, and
# exports only the METIS_* API.

cmake_minimum_required(VERSION 3.18)

# Link the C runtime statically on Windows so metis.dll needs no VC++ redist.
# The policy default makes GKlib's older cmake_minimum_required honour it too.
set(CMAKE_POLICY_DEFAULT_CMP0091 NEW)
set(CMAKE_MSVC_RUNTIME_LIBRARY "MultiThreaded$<$<CONFIG:Debug>:Debug>")

project(metis_native LANGUAGES C)

# The same seed has to give the same result on every platform. By default, GCC
# and Clang turn a*b+c into one fused instruction where the CPU always has one
# (arm64, not x64). It rounds once instead of twice, and METIS compares the
# results, so it made other choices on arm64. MSVC does not fuse by default
# since Visual Studio 2022.
if(NOT MSVC)
  add_compile_options(-ffp-contract=off)
endif()

set(METIS_SOURCE_DIR "${CMAKE_CURRENT_SOURCE_DIR}/external/METIS"
    CACHE PATH "METIS source tree (KarypisLab/METIS)")
set(GKLIB_SOURCE_DIR "${CMAKE_CURRENT_SOURCE_DIR}/external/GKlib"
    CACHE PATH "GKlib source tree (KarypisLab/GKlib)")
option(METIS_BUILD_TESTS "Build the native tests" ON)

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
add_library(metis_gklib_shim OBJECT src/gklib_shim.c src/metis_random.c)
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
# METIS shared libraries
#-------------------------------------------------------------------------------
file(GLOB _metis_sources CONFIGURE_DEPENDS "${METIS_SOURCE_DIR}/libmetis/*.c")
# frename.c only adds Fortran-style aliases (metis_partgraphkway_ and so on),
# which .NET never calls.
list(FILTER _metis_sources EXCLUDE REGEX "/frename\\.c$")

# Apply patches/*.patch to copies of the files they change, so the submodule
# stays as upstream published it, and compile those copies instead.
find_package(Git REQUIRED)
file(GLOB _patches CONFIGURE_DEPENDS "${CMAKE_CURRENT_SOURCE_DIR}/patches/*.patch")
set_property(DIRECTORY APPEND PROPERTY CMAKE_CONFIGURE_DEPENDS ${_patches})
set(_staging_dir "${CMAKE_CURRENT_BINARY_DIR}/patch-staging")
set(_patched_dir "${CMAKE_CURRENT_BINARY_DIR}/patched")
set(_patched_files)
foreach(_patch IN LISTS _patches)
  file(STRINGS "${_patch}" _targets REGEX "^\\+\\+\\+ b/")
  list(TRANSFORM _targets REPLACE "^\\+\\+\\+ b/([^\t]+).*$" "\\1")
  list(APPEND _patched_files ${_targets})
endforeach()
list(REMOVE_DUPLICATES _patched_files)
foreach(_file IN LISTS _patched_files)
  configure_file("${METIS_SOURCE_DIR}/${_file}" "${_staging_dir}/${_file}" COPYONLY)
endforeach()
foreach(_patch IN LISTS _patches)
  # Without the ceiling, git finds this repository around the build directory
  # and skips every file in the patch without an error.
  execute_process(
    COMMAND "${CMAKE_COMMAND}" -E env "GIT_CEILING_DIRECTORIES=${CMAKE_CURRENT_BINARY_DIR}"
      "${GIT_EXECUTABLE}" apply --ignore-whitespace "${_patch}"
    WORKING_DIRECTORY "${_staging_dir}"
    RESULT_VARIABLE _result
    ERROR_VARIABLE _error)
  if(NOT _result EQUAL 0)
    message(FATAL_ERROR "${_patch} does not apply to ${METIS_SOURCE_DIR}:\n${_error}")
  endif()
endforeach()
foreach(_file IN LISTS _patched_files)
  file(SHA256 "${METIS_SOURCE_DIR}/${_file}" _original_hash)
  file(SHA256 "${_staging_dir}/${_file}" _patched_hash)
  if(_original_hash STREQUAL _patched_hash)
    message(FATAL_ERROR "The patches left ${_file} unchanged.")
  endif()
  # Copies only when the content differs, so a new configure does not rebuild.
  configure_file("${_staging_dir}/${_file}" "${_patched_dir}/${_file}" COPYONLY)
  # Patched headers are found through the include directories instead.
  if(_file MATCHES "\\.c$")
    list(REMOVE_ITEM _metis_sources "${METIS_SOURCE_DIR}/${_file}")
    list(APPEND _metis_sources "${_patched_dir}/${_file}")
  endif()
endforeach()
message(STATUS "METIS files patched: ${_patched_files}")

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

# Adds one METIS library. The .NET bindings hard-code the types: idx_t is int in
# metis and long in metis64, and real_t is float in both (docs/design.md says why).
function(add_metis_library target idx_width)
  add_library(${target} SHARED ${_metis_sources} $<TARGET_OBJECTS:metis_gklib_shim>)
  set_target_properties(${target} PROPERTIES
    C_STANDARD 99
    C_STANDARD_REQUIRED ON
    C_EXTENSIONS ON
    POSITION_INDEPENDENT_CODE ON)

  # Patched headers have to be found before the originals. The patches include
  # src/metis_random.h.
  target_include_directories(${target}
    PUBLIC "${_patched_dir}/include" "${METIS_SOURCE_DIR}/include"
    PRIVATE "${METIS_SOURCE_DIR}/libmetis" "${CMAKE_CURRENT_SOURCE_DIR}/src")

  # metis.h leaves the widths undefined; upstream's Makefile prepends them to the
  # header, and we pass them to everything that includes it instead.
  target_compile_definitions(${target}
    PUBLIC IDXTYPEWIDTH=${idx_width} REALTYPEWIDTH=32)

  # GKlib's target already carries NDEBUG/NDEBUG2, the TLS keyword, LINUX and
  # the regex/getline/execinfo feature macros; METIS needs the same ones.
  target_link_libraries(${target} PRIVATE GKlib::GKlib)

  if(MSVC)
    # _WINDLL makes METIS_API expand to __declspec(dllexport), so exactly the
    # METIS_* functions declared in metis.h are exported from the DLL.
    target_compile_definitions(${target} PRIVATE _WINDLL _CRT_SECURE_NO_WARNINGS)
    target_compile_options(${target} PRIVATE /Gy)
    # The map lets CI check which GKlib code ends up in the DLL.
    target_link_options(${target} PRIVATE /OPT:REF /OPT:ICF "/MAP:${CMAKE_CURRENT_BINARY_DIR}/${target}.map")
  else()
    target_compile_definitions(${target} PRIVATE _FILE_OFFSET_BITS=64)
    target_compile_options(${target} PRIVATE -fno-strict-aliasing)
  endif()

  if(CMAKE_SYSTEM_NAME STREQUAL "Linux")
    target_link_options(${target} PRIVATE
      "LINKER:--version-script=${CMAKE_CURRENT_SOURCE_DIR}/exports/metis.map"
      "LINKER:--no-undefined"
      "LINKER:--gc-sections"
      "LINKER:-z,noexecstack")
    target_compile_options(${target} PRIVATE -ffunction-sections -fdata-sections)
    set_property(TARGET ${target} APPEND PROPERTY LINK_DEPENDS "${CMAKE_CURRENT_SOURCE_DIR}/exports/metis.map")
  elseif(APPLE)
    target_link_options(${target} PRIVATE
      "LINKER:-exported_symbols_list,${CMAKE_CURRENT_SOURCE_DIR}/exports/metis.exp"
      "LINKER:-dead_strip")
    set_property(TARGET ${target} APPEND PROPERTY LINK_DEPENDS "${CMAKE_CURRENT_SOURCE_DIR}/exports/metis.exp")
  endif()

  # The package wants exactly these files per RID, so only the runtime part
  # (the .dll, .so or .dylib) goes in the "runtime" install component.
  install(TARGETS ${target}
    RUNTIME DESTINATION . COMPONENT runtime
    LIBRARY DESTINATION . COMPONENT runtime
    ARCHIVE DESTINATION lib COMPONENT dev)

  if(METIS_BUILD_TESTS)
    add_metis_tests(${target} ${idx_width})
  endif()
endfunction()

#-------------------------------------------------------------------------------
# Tests: each library gets its own set, with its name as the prefix.
#-------------------------------------------------------------------------------
function(add_metis_tests target idx_width)
  add_executable(${target}_smoke test/smoke.c)
  target_link_libraries(${target}_smoke PRIVATE ${target} ${CMAKE_DL_LIBS})
  target_compile_definitions(${target}_smoke PRIVATE
    EXPECTED_IDX_WIDTH=${idx_width} EXPECTED_REAL_WIDTH=32)
  add_executable(${target}_options test/options.c)
  target_link_libraries(${target}_options PRIVATE ${target})
  target_include_directories(${target}_options PRIVATE src)
  # Keep the tests next to the library so Windows finds the DLL.
  set_target_properties(${target} ${target}_smoke ${target}_options PROPERTIES
    RUNTIME_OUTPUT_DIRECTORY "${CMAKE_CURRENT_BINARY_DIR}/bin"
    LIBRARY_OUTPUT_DIRECTORY "${CMAKE_CURRENT_BINARY_DIR}/bin")
  add_test(NAME ${target}_smoke COMMAND ${target}_smoke "$<TARGET_FILE:${target}>")
  add_test(NAME ${target}_regressions COMMAND ${target}_options regressions)
  add_test(NAME ${target}_large COMMAND ${target}_options large)
  # Every round runs all combinations of the on/off and enum options. The k-way
  # rounds are the slow ones, so each is a test of its own for ctest --parallel.
  foreach(_round RANGE 1 4)
    add_test(NAME ${target}_options_kway_${_round} COMMAND ${target}_options kway ${_round} ${_round})
  endforeach()
  add_test(NAME ${target}_options_recursive COMMAND ${target}_options recursive 1 32)
  add_test(NAME ${target}_options_nodend COMMAND ${target}_options nodend 1 4)
  add_test(NAME ${target}_options_mesh COMMAND ${target}_options mesh 1 4)
  # The generators of other METIS builds, by their number in src/metis_random.h.
  foreach(_generator RANGE 1 3)
    add_test(NAME ${target}_compat_${_generator} COMMAND ${target}_options compat ${_generator})
  endforeach()
endfunction()

if(METIS_BUILD_TESTS)
  enable_testing()
endif()
add_metis_library(metis 32)
add_metis_library(metis64 64)

if(METIS_BUILD_TESTS)
  add_executable(metis_random test/random.c src/metis_random.c)
  target_include_directories(metis_random PRIVATE src)
  set_target_properties(metis_random PROPERTIES
    RUNTIME_OUTPUT_DIRECTORY "${CMAKE_CURRENT_BINARY_DIR}/bin")
  add_test(NAME metis_random COMMAND metis_random)
  add_subdirectory(test/stock)

  # METIS bugs often show as endless loops, so give every test a time limit.
  get_property(_tests DIRECTORY PROPERTY TESTS)
  set_tests_properties(${_tests} PROPERTIES TIMEOUT 300)
endif()
