# Design decisions

Why the library is built the way it is. The [README](../README.md) explains how to use it, and
[native/README.md](../native/README.md) covers the native build.

## Managed library

- **Two layers.** `MetisNative` binds the C API, and `MetisGraph` builds on it for everyday use. The
  low level stays public for code that already has METIS arrays.
- **Pointer and span overloads.** The pointer overloads of `MetisNative` match `metis.h` exactly and
  check nothing. The span overloads need no unsafe code, and an empty span means `NULL`, which is how
  METIS marks an optional array.
- **Invalid input is rejected before METIS runs.** METIS checks graphs only in debug builds. Bad input
  makes it corrupt memory or never return, which takes the whole process down. The span overloads
  therefore check sizes, the CSR structure and the weights, and throw. METIS checks the option values
  itself and reports problems through `MetisStatus`.
- **The native library is checked once per process.** Linux distributions ship METIS 5.1.0, whose
  option slots differ from 5.2.1. If that copy is found first, the span overloads throw instead of
  running with the wrong options.
- **`LibraryImport`, not `DllImport`.** The marshalling code is generated at compile time, which works
  with trimming and native AOT. Calls are marked `cdecl`, because 32-bit Windows defaults to `stdcall`.
- **32-bit `idx_t` and `real_t`.** They map to `int` and `float`.
- **Assembly name `Metis.Net`, namespace `Metis`.** An assembly called `Metis.dll` would collide with
  the native `metis.dll`, because Windows file names ignore case.
- **Mesh functions are left out.** They can be added in the same way when someone needs them.

## Native library

- **One package with every platform.** Each platform gets a single file that contains METIS and GKlib,
  so users install nothing else.
- **METIS and GKlib are pinned git submodules, and stay unmodified.** Bug fixes are patches that the
  build applies to copies.
- **METIS may not touch process-wide state.** GKlib replaces signal handlers and shares `rand()`
  between threads, which breaks .NET's own handlers and makes seeded results depend on other threads.
  The build redirects both to thread-local versions.
