/*
 * Thread-local stand-ins for signal(), raise(), rand() and srand(), used by
 * GKlib and METIS through the macros in gklib_shim.h. See that file for why.
 */
#define METISNET_GKLIB_SHIM_IMPL
#include "gklib_shim.h"

#include <stdint.h>

#if defined(_MSC_VER)
#define METISNET_TLS __declspec(thread)
#else
#define METISNET_TLS __thread
#endif

/*----------------------------------------------------------------------------
 * signal() and raise()
 *--------------------------------------------------------------------------*/

/* GKlib only traps SIGABRT (its SIGMEM) and SIGTERM (its SIGERR). */
static METISNET_TLS metisnet_sighandler_t trapped[2] = {SIG_DFL, SIG_DFL};

static int slot(int sig) {
  switch (sig) {
  case SIGABRT: return 0;
  case SIGTERM: return 1;
  default: return -1;
  }
}

metisnet_sighandler_t metisnet_signal(int sig, metisnet_sighandler_t handler) {
  int i = slot(sig);
  metisnet_sighandler_t previous;

  if (i < 0)
    return signal(sig, handler);

  previous = trapped[i];
  trapped[i] = handler;
  return previous;
}

int metisnet_raise(int sig) {
  int i = slot(sig);

  if (i < 0 || trapped[i] == SIG_DFL)
    return raise(sig); /* not trapped on this thread: behave like raise() */

  if (trapped[i] != SIG_IGN)
    trapped[i](sig); /* gk_sigthrow() longjmps back to the METIS API call */
  return 0;
}

/*----------------------------------------------------------------------------
 * rand() and srand(): splitmix64, one state per thread. Values are in
 * [0, RAND_MAX] like the C library's, because GKlib scales by RAND_MAX.
 *--------------------------------------------------------------------------*/

static METISNET_TLS uint64_t rng_state;
static METISNET_TLS int rng_seeded;

void metisnet_srand(unsigned int seed) {
  rng_state = (uint64_t)seed;
  rng_seeded = 1;
}

int metisnet_rand(void) {
  uint64_t z;

  if (!rng_seeded)
    metisnet_srand(1); /* as if srand(1), like the C library */

  z = (rng_state += UINT64_C(0x9E3779B97F4A7C15));
  z = (z ^ (z >> 30)) * UINT64_C(0xBF58476D1CE4E5B9);
  z = (z ^ (z >> 27)) * UINT64_C(0x94D049BB133111EB);
  z ^= z >> 31;
  return (int)((z >> 33) & (uint64_t)RAND_MAX);
}
