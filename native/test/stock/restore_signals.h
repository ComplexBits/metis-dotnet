/*
 * Force-included into unmodified GKlib and METIS on Linux without glibc.
 *
 * On an internal error, GKlib raises a signal and leaves its handler with
 * longjmp(). musl blocks the signal while the handler runs, and its setjmp() and
 * longjmp() do not restore that. The next error then does nothing, so METIS goes
 * on with a graph that it just refused, and crashes or returns nonsense. This
 * makes both functions restore the blocked signals. Our own libraries do not have
 * the problem, because src/gklib_shim.c does not use real signals.
 */
#include <setjmp.h>

#undef setjmp
#define setjmp(buffer) sigsetjmp(buffer, 1)
#define longjmp siglongjmp
