/*
 * Force-included into the GKlib and METIS source files that call signal(),
 * raise(), rand() or srand() (CMakeLists.txt finds them). It gives GKlib
 * thread-local versions of that C library state, which is process-wide
 * otherwise and so shared with the .NET runtime and every other thread.
 *
 * signal() and raise(): on entry to every API function, GKlib's gk_sigtrap()
 * installs process-wide SIGABRT and SIGTERM handlers with signal(). On an
 * internal error, GKlib (gk_errexit) and METIS raise() one of those signals,
 * and the handler longjmps back to the API function, which returns an error
 * code. Inside a .NET process that is harmful:
 *  - it replaces the runtime's own SIGTERM and SIGABRT handlers for the
 *    duration of every call, so a SIGTERM (for example `docker stop`) that
 *    lands then longjmps on whatever thread receives it;
 *  - on glibc, signal() has System V semantics, so the runtime's handlers are
 *    put back without SA_SIGINFO and with SA_RESETHAND;
 *  - concurrent calls race on the process-wide table and can leave GKlib's
 *    handler installed, or the default one, after every call has returned.
 *
 * rand() and srand(): METIS seeds the generator on every call (with 4321 when
 * no seed is given), so results are meant to be reproducible. With the C
 * library's generator, concurrent calls on other threads consume the same
 * sequence (and contend on its lock on glibc), so seeded results are not.
 * The C library's generator also differs per platform, and on Windows RAND_MAX
 * is only 32767, so METIS would never pick a random vertex above that number.
 * The generator here gives the same 31-bit numbers everywhere.
 *
 * Errors still unwind to the METIS API function that trapped them, seeded
 * calls are reproducible on any thread, and the process's signal handlers and
 * rand() sequence are never touched.
 */
#ifndef METISNET_GKLIB_SHIM_H
#define METISNET_GKLIB_SHIM_H

/* The headers below are now the first system headers in every file that
   includes this one, so first set the same feature-test macro that gk_arch.h
   sets before its own includes. */
#if defined(LINUX) && !defined(_XOPEN_SOURCE)
#define _XOPEN_SOURCE 600
#endif
#include <signal.h>
#include <stdlib.h>

typedef void (*metisnet_sighandler_t)(int);

metisnet_sighandler_t metisnet_signal(int sig, metisnet_sighandler_t handler);
int metisnet_raise(int sig);
#define METISNET_RAND_MAX 0x7fffffff
int metisnet_rand(void); /* in [0, METISNET_RAND_MAX] on every platform */
void metisnet_srand(unsigned int seed);

#ifndef METISNET_GKLIB_SHIM_IMPL
#define signal metisnet_signal
#define raise  metisnet_raise
#define rand   metisnet_rand
#define srand  metisnet_srand
/* GKlib's RandomInRange() scales rand() by RAND_MAX. */
#undef RAND_MAX
#define RAND_MAX METISNET_RAND_MAX
#endif

#endif
