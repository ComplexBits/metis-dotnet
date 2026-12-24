/*
 * Thread-local stand-ins for signal() and raise(), used by GKlib and METIS
 * through the macros in gklib_shim.h. See that file for why. The ones for rand()
 * and srand() are in metis_random.c.
 */
#define METISNET_GKLIB_SHIM_IMPL
#include "gklib_shim.h"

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
