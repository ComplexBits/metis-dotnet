/*
 * Checks the generators of src/metis_random.c: the first numbers against known
 * ones, and on Linux with glibc and on Windows all numbers against rand().
 */
#include <stdio.h>
#include <stdlib.h>

#include "metis_random.h"

static int failures;

static void expect(const char *what, unsigned int seed, int index, int got, int expected) {
  if (got == expected) return;
  fprintf(stderr, "FAIL %s, seed %u, number %d: got %d, expected %d\n", what, seed, index, got, expected);
  failures++;
}

static void check_known(const char *what, int generator, unsigned int seed, int skip, const int *expected) {
  int i;
  if (!metisnet_use_random(generator)) {
    fprintf(stderr, "FAIL %s: not available\n", what);
    failures++;
    return;
  }
  metisnet_srand(seed);
  for (i = 0; i < skip; i++) metisnet_rand();
  for (i = 0; i < 5; i++) expect(what, seed, skip + i, metisnet_rand(), expected[i]);
}

/* The C library's own generator, which METIS built on this platform uses. */
static void check_c_library(const char *what, int generator) {
  static const unsigned int seeds[] = {0, 1, 2, 42, 4321, 123456789, 0x7ffffffe, 0x7fffffff,
                                       0x80000000, 0x80000001, 0xfffffff9, 0xffffffff};
  size_t s;
  int i;
  metisnet_use_random(generator);
  for (s = 0; s < sizeof(seeds) / sizeof(seeds[0]); s++) {
    srand(seeds[s]);
    metisnet_srand(seeds[s]);
    for (i = 0; i < 1000 && !failures; i++) expect(what, seeds[s], i, metisnet_rand(), rand());
  }
}

int main(void) {
  static const int splitmix64[] = {1216681718, 1601554128, 2085212535, 954254152, 954051180};
  static const int glibc[] = {1804289383, 846930886, 1681692777, 1714636915, 1957747793};
  static const int windows[] = {41, 18467, 6334, 26500, 19169};
  static const int gklib[] = {378124342, 1421327375, 1611735470, 672320353, 25090162};
  static const int gklib_negative[] = {1544243956, 896362073, 1445055516, 2139578604, 1930832233};

  check_known("splitmix64", METISNET_RANDOM_SPLITMIX64, 1, 0, splitmix64);
  check_known("glibc", METISNET_RANDOM_GLIBC, 1, 0, glibc);
  check_known("Windows", METISNET_RANDOM_WINDOWS, 1, 0, windows);
  /* Up to the 10000th number for the seed 5489, whose value the C++ standard gives
     for std::mt19937_64: 9981545732273789042. */
  check_known("GKlib", METISNET_RANDOM_GKLIB, 5489, 9995, gklib);
  /* GKlib extends the seed to 64 bits. std::mt19937_64 gives these for (uint64_t)-7. */
  check_known("GKlib", METISNET_RANDOM_GKLIB, (unsigned int)-7, 0, gklib_negative);

  if (metisnet_use_random(4) || metisnet_use_random(-2)) {
    fprintf(stderr, "FAIL: accepted a generator that does not exist\n");
    failures++;
  }
  if (!metisnet_use_random(-1) || metisnet_current_random() != METISNET_RANDOM_SPLITMIX64) {
    fprintf(stderr, "FAIL: -1 is not the default generator\n");
    failures++;
  }

#if defined(__GLIBC__)
  check_c_library("rand() of glibc", METISNET_RANDOM_GLIBC);
#elif defined(_WIN32)
  check_c_library("rand() of Windows", METISNET_RANDOM_WINDOWS);
#endif

  if (failures) return 1;
  printf("all checks passed\n");
  return 0;
}
