/*
 * The random number generators of metis_random.h. The ones that other METIS
 * builds use are written from descriptions of the algorithms, not from the
 * source code of those libraries. test/random.c checks their numbers.
 */
#include "metis_random.h"

#include <stdint.h>

#if defined(_MSC_VER)
#define METISNET_TLS __declspec(thread)
#else
#define METISNET_TLS __thread
#endif

#define GLIBC_WORDS 31
#define GKLIB_WORDS 312

typedef struct {
  uint32_t words[GLIBC_WORDS];
  int next;
} glibc_state;

typedef struct {
  uint64_t words[GKLIB_WORDS];
  int next;
} gklib_state;

static METISNET_TLS struct {
  int generator;
  int seeded;
  union {
    uint64_t splitmix64;
    uint32_t windows;
    glibc_state glibc;
    gklib_state gklib;
  } state;
} current;

/*----------------------------------------------------------------------------
 * The default: splitmix64
 *--------------------------------------------------------------------------*/

static int splitmix64_rand(uint64_t *state) {
  uint64_t z = (*state += UINT64_C(0x9E3779B97F4A7C15));
  z = (z ^ (z >> 30)) * UINT64_C(0xBF58476D1CE4E5B9);
  z = (z ^ (z >> 27)) * UINT64_C(0x94D049BB133111EB);
  z ^= z >> 31;
  return (int)((z >> 33) & METISNET_RAND_MAX);
}

/*----------------------------------------------------------------------------
 * glibc: an additive feedback generator, x[i] = x[i-3] + x[i-31] mod 2^32. It
 * returns the upper 31 bits. A Lehmer generator (16807 mod 2^31-1) fills the
 * first 31 words, and the next 310 numbers are thrown away.
 *--------------------------------------------------------------------------*/

static int glibc_rand(glibc_state *s) {
  /* words[next] holds x[i-31], and x[i] replaces it. */
  uint32_t x = s->words[s->next] += s->words[(s->next + GLIBC_WORDS - 3) % GLIBC_WORDS];
  s->next = (s->next + 1) % GLIBC_WORDS;
  return (int)(x >> 1);
}

static void glibc_srand(glibc_state *s, unsigned int seed) {
  /* glibc takes the seed as a signed number, and 1 instead of 0. */
  int64_t word = seed == 0 ? 1 : (int32_t)seed;
  int i;

  s->words[0] = (uint32_t)word;
  for (i = 1; i < GLIBC_WORDS; i++) {
    word = word * 16807 % 2147483647;
    if (word < 0)
      word += 2147483647;
    s->words[i] = (uint32_t)word;
  }
  s->next = 3;
  for (i = 0; i < 10 * GLIBC_WORDS; i++)
    glibc_rand(s);
}

/*----------------------------------------------------------------------------
 * The C runtime of Windows: a linear congruential generator that returns 15 bits.
 *--------------------------------------------------------------------------*/

static int windows_rand(uint32_t *state) {
  *state = *state * 214013u + 2531011u;
  return (int)((*state >> 16) & 0x7fff);
}

/*----------------------------------------------------------------------------
 * GKlib's own generator, which it uses when it is built with GKRAND: the 64-bit
 * Mersenne Twister (MT19937-64) by Matsumoto and Nishimura, of which METIS takes
 * the lower 31 bits.
 *--------------------------------------------------------------------------*/

static void gklib_srand(gklib_state *s, unsigned int seed) {
  int i;

  /* GKlib takes the seed as a 64-bit number, so a negative one is extended. */
  s->words[0] = (uint64_t)(int64_t)(int32_t)seed;
  for (i = 1; i < GKLIB_WORDS; i++) {
    uint64_t previous = s->words[i - 1];
    s->words[i] = (previous ^ (previous >> 62)) * UINT64_C(6364136223846793005) + (uint64_t)i;
  }
  s->next = 0;
}

static int gklib_rand(gklib_state *s) {
  /* Each word is replaced just before it is used, not all of them at once. */
  int i = s->next, after = (i + 1) % GKLIB_WORDS;
  uint64_t x = (s->words[i] & UINT64_C(0xFFFFFFFF80000000)) | (s->words[after] & UINT64_C(0x7FFFFFFF));

  x = s->words[(i + 156) % GKLIB_WORDS] ^ (x >> 1) ^ (x & 1 ? UINT64_C(0xB5026F5AA96619E9) : 0);
  s->words[i] = x;
  s->next = after;

  x ^= (x >> 29) & UINT64_C(0x5555555555555555);
  x ^= (x << 17) & UINT64_C(0x71D67FFFEDA60000);
  x ^= (x << 37) & UINT64_C(0xFFF7EEE000000000);
  x ^= x >> 43;
  return (int)(x & METISNET_RAND_MAX);
}

/*----------------------------------------------------------------------------
 * The functions of metis_random.h
 *--------------------------------------------------------------------------*/

int metisnet_use_random(long long generator) {
  if (generator == -1)
    generator = METISNET_RANDOM_SPLITMIX64;
  if (generator < METISNET_RANDOM_SPLITMIX64 || generator > METISNET_RANDOM_GKLIB)
    return 0;

  if (current.generator != (int)generator) {
    current.generator = (int)generator;
    current.seeded = 0; /* the state is another generator's */
  }
  return 1;
}

int metisnet_current_random(void) { return current.generator; }

void metisnet_srand(unsigned int seed) {
  switch (current.generator) {
  case METISNET_RANDOM_GLIBC: glibc_srand(&current.state.glibc, seed); break;
  case METISNET_RANDOM_WINDOWS: current.state.windows = seed; break;
  case METISNET_RANDOM_GKLIB: gklib_srand(&current.state.gklib, seed); break;
  default: current.state.splitmix64 = seed; break;
  }
  current.seeded = 1;
}

int metisnet_rand(void) {
  if (!current.seeded)
    metisnet_srand(1); /* as if srand(1), like the C library */

  switch (current.generator) {
  case METISNET_RANDOM_GLIBC: return glibc_rand(&current.state.glibc);
  case METISNET_RANDOM_WINDOWS: return windows_rand(&current.state.windows);
  case METISNET_RANDOM_GKLIB: return gklib_rand(&current.state.gklib);
  default: return splitmix64_rand(&current.state.splitmix64);
  }
}
