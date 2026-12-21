/*
 * Force-included into every GKlib and METIS source file (see CMakeLists.txt).
 *
 * On entry to every API function, GKlib's gk_sigtrap() installs process-wide
 * SIGABRT and SIGTERM handlers with signal(). On an internal error, GKlib
 * (gk_errexit) and METIS raise() one of those signals, and the handler
 * longjmps back to the API function, which returns an error code.
 *
 * Inside a .NET process this is harmful:
 *  - it replaces the runtime's own SIGTERM and SIGABRT handlers for the
 *    duration of every call, so a SIGTERM (for example `docker stop`) that
 *    lands then longjmps on whatever thread receives it;
 *  - on glibc, signal() has System V semantics, so the runtime's handlers are
 *    put back without SA_SIGINFO and with SA_RESETHAND;
 *  - concurrent calls on different threads race on the process-wide table
 *    and can leave GKlib's handler installed after every call has returned.
 *
 * These macros route GKlib's and METIS's signal() and raise() calls to the
 * thread-local versions in signal_shim.c. Errors still unwind to the METIS API
 * function that trapped them, but the process's signal handlers are never
 * touched.
 */
#ifndef METISNET_SIGNAL_SHIM_H
#define METISNET_SIGNAL_SHIM_H

/* <signal.h> is now the first system header in every file, so first set the
   same feature-test macro that gk_arch.h sets before its own includes. */
#if defined(LINUX) && !defined(_XOPEN_SOURCE)
#define _XOPEN_SOURCE 600
#endif
#include <signal.h>

typedef void (*metisnet_sighandler_t)(int);

metisnet_sighandler_t metisnet_signal(int sig, metisnet_sighandler_t handler);
int metisnet_raise(int sig);

#ifndef METISNET_SIGNAL_SHIM_IMPL
#define signal metisnet_signal
#define raise  metisnet_raise
#endif

#endif
