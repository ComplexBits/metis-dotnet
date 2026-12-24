# METIS and GKlib as upstream publishes them, without our patches and shim, to
# test that src/metis_random.c gives the results of other METIS builds. They run
# the same cases as metis_options and have to get the same fingerprints.
#
# This is a directory of its own because CMake applies the forced include of
# gklib_shim.h to the METIS sources of the directory above.

file(GLOB _stock_metis "${METIS_SOURCE_DIR}/libmetis/*.c")
list(FILTER _stock_metis EXCLUDE REGEX "/frename\\.c$")
file(GLOB _stock_gklib "${GKLIB_SOURCE_DIR}/src/*.c")
list(FILTER _stock_gklib EXCLUDE REGEX "/random\\.c$")

add_library(gklib_stock STATIC ${_stock_gklib})
target_compile_definitions(gklib_stock PUBLIC $<TARGET_PROPERTY:GKlib,COMPILE_DEFINITIONS>)
target_compile_options(gklib_stock PRIVATE $<TARGET_PROPERTY:GKlib,COMPILE_OPTIONS>)
target_include_directories(gklib_stock PUBLIC $<TARGET_PROPERTY:GKlib,INCLUDE_DIRECTORIES>)
if(NOT WIN32)
  target_link_libraries(gklib_stock PUBLIC m)
endif()

# The numbers are those of src/metis_random.h. There is no stand-in for the
# rand() of musl and macOS, so there only GKlib's own generator is tested.
include(CheckSymbolExists)
check_symbol_exists(__GLIBC__ stdlib.h METISNET_GLIBC)
set(_stock_generators 3)
if(METISNET_GLIBC)
  list(APPEND _stock_generators 1)
elseif(WIN32)
  list(APPEND _stock_generators 2)
elseif(CMAKE_SYSTEM_NAME STREQUAL "Linux")
  target_compile_options(gklib_stock PUBLIC
    -include "${CMAKE_CURRENT_SOURCE_DIR}/restore_signals.h")
endif()

foreach(_target IN ITEMS metis metis64)
  if(_target STREQUAL "metis")
    set(_width 32)
  else()
    set(_width 64)
  endif()

  add_library(${_target}_stock STATIC ${_stock_metis})
  set_target_properties(${_target}_stock PROPERTIES
    C_STANDARD 99 C_STANDARD_REQUIRED ON C_EXTENSIONS ON)
  target_include_directories(${_target}_stock
    PUBLIC "${METIS_SOURCE_DIR}/include" PRIVATE "${METIS_SOURCE_DIR}/libmetis")
  target_compile_definitions(${_target}_stock PUBLIC IDXTYPEWIDTH=${_width} REALTYPEWIDTH=32)
  target_link_libraries(${_target}_stock PUBLIC gklib_stock)
  if(MSVC)
    target_compile_definitions(${_target}_stock PRIVATE _CRT_SECURE_NO_WARNINGS)
  else()
    target_compile_definitions(${_target}_stock PRIVATE _FILE_OFFSET_BITS=64)
    target_compile_options(${_target}_stock PRIVATE -fno-strict-aliasing)
  endif()

  # GKlib picks the generator when it compiles random.c.
  foreach(_generator IN LISTS _stock_generators)
    set(_test ${_target}_stock_${_generator})
    add_executable(${_test} ../options.c "${GKLIB_SOURCE_DIR}/src/random.c")
    target_link_libraries(${_test} PRIVATE ${_target}_stock)
    target_include_directories(${_test} PRIVATE "${PROJECT_SOURCE_DIR}/src")
    if(_generator EQUAL 3)
      target_compile_definitions(${_test} PRIVATE USE_GKRAND)
    endif()
    set_target_properties(${_test} PROPERTIES
      RUNTIME_OUTPUT_DIRECTORY "${PROJECT_BINARY_DIR}/bin")
    add_test(NAME ${_test} COMMAND ${_test} compat ${_generator})
    set_tests_properties(${_test} PROPERTIES TIMEOUT 300)
  endforeach()
endforeach()
