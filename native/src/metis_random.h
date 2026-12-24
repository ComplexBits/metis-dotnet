/*
 * The random number generators that METIS can use in this build. gklib_shim.h
 * sends every rand() and srand() of GKlib and METIS here, and
 * patches/0005-random-generator-option.patch adds the option that picks one.
 *
 * All of them keep their state per thread and give the same numbers on every
 * platform.
 */
#ifndef METISNET_RANDOM_H
#define METISNET_RANDOM_H

/* The slot of the options array that picks the generator, the last of the 40.
   METIS uses the slots from 0 up and leaves this one alone. */
#define METISNET_OPTION_RANDOM 39

/* The values are part of the .NET API (MetisRandomGenerator). */
enum {
  METISNET_RANDOM_SPLITMIX64 = 0, /* also when the option is not set (-1) */
  METISNET_RANDOM_GLIBC = 1,      /* METIS built on Linux with glibc */
  METISNET_RANDOM_WINDOWS = 2,    /* METIS built on Windows */
  METISNET_RANDOM_GKLIB = 3       /* METIS built with GKRAND */
};

#define METISNET_RAND_MAX 0x7fffffff

/* Picks the generator for this thread, from now until the next call. Returns 0
   and changes nothing if there is no such generator. */
int metisnet_use_random(long long generator);
int metisnet_current_random(void);

/* Stand-ins for srand() and rand(). rand() is in [0, METISNET_RAND_MAX], and
   with METISNET_RANDOM_WINDOWS it stays below 32768. */
void metisnet_srand(unsigned int seed);
int metisnet_rand(void);

#endif
