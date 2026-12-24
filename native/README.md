# Native METIS libraries

This folder builds [METIS](https://github.com/KarypisLab/METIS) and
[GKlib](https://github.com/KarypisLab/GKlib) into two shared libraries per
platform for the metis-dotnet NuGet package: `metis` with 32-bit integers and
`metis64` with 64-bit integers.

| RID                | Files                                 | Built on                                  |
|--------------------|---------------------------------------|-------------------------------------------|
| `win-x64`          | `metis.dll`, `metis64.dll`            | `windows-2022`, MSVC, static CRT          |
| `win-arm64`        | `metis.dll`, `metis64.dll`            | `windows-11-arm`, MSVC, static CRT        |
| `linux-x64`        | `libmetis.so`, `libmetis64.so`        | `manylinux_2_28` container (glibc 2.28+)  |
| `linux-arm64`      | `libmetis.so`, `libmetis64.so`        | `manylinux_2_28` container (glibc 2.28+)  |
| `linux-musl-x64`   | `libmetis.so`, `libmetis64.so`        | `musllinux_1_2` container (musl 1.2.2+)   |
| `linux-musl-arm64` | `libmetis.so`, `libmetis64.so`        | `musllinux_1_2` container (musl 1.2.2+)   |
| `osx-x64`          | `libmetis.dylib`, `libmetis64.dylib`  | `macos-15-intel`, macOS 11.0+             |
| `osx-arm64`        | `libmetis.dylib`, `libmetis64.dylib`  | `macos-15-intel`, macOS 11.0+             |

The `linux-musl` libraries are for Alpine Linux, which has musl as its C library.
A library built for glibc does not load there.

GKlib is linked into each library statically, and only the 13 `METIS_*` API
functions from `metis.h` are exported, so `[LibraryImport("metis")]` and
`[LibraryImport("metis64")]` find the same files on every platform.

## Layout

- `external/METIS`, `external/GKlib`: upstream source, pinned as git
  submodules. METIS is a development version 44 commits after the 5.2.1 release.
  It still reports itself as 5.2.1, but numbers its options differently.
- `patches/`: fixes for METIS bugs and the option for the random number
  generator, applied by CMake to copies in the build directory. The submodules
  stay as upstream published them.
- `src/`: thread-local versions of the C library functions that GKlib shares with
  the whole process, and the random number generators.
- `CMakeLists.txt`: the build. GKlib is built with its own CMake project as a
  static archive. METIS's CMake project is not used, because its
  `conf/gkbuild.cmake` adds `-march=native` (the binary would only run on CPUs
  like the build machine's) and expects GKlib to be installed first.
- `exports/`: the export lists for the Linux and macOS linkers. On Windows,
  `METIS_API` exports the same functions.
- `test/smoke.c`: partitions and orders a small grid graph, checks the
  `idx_t` and `real_t` widths, and checks that only `METIS_*` is exported.
- `test/options.c`: runs METIS with every combination of its on/off and enum
  options on small random graphs and meshes, on a graph with more than 32768
  vertices, and with the inputs that crashed unpatched METIS, and checks the
  results. In `metis64`, half of the cases have weights that do not fit in 32
  bits. It also compares all results with recorded fingerprints, so it fails if
  a platform gives other results than the rest.
- `test/random.c`: checks the random number generators against known numbers, and
  against the C library's `rand()` on Linux with glibc and on Windows.
- `test/stock/`: builds METIS and GKlib without our patches and shim, and checks
  that they give the same results as our libraries with the generator of that
  build. With musl they need one change, because METIS cannot recover from more
  than one internal error there (see `restore_signals.h`).
- `licenses/`: copies of the upstream license files, shipped in the package.
  CI checks that they match the pinned submodules.

## Integer and float widths

`idx_t` and `real_t` are fixed at build time and must match the types the
.NET bindings use. `CMakeLists.txt` builds the same sources, with the same
patches, once for each library:

| Library   | `idx_t`         | `real_t`         |
|-----------|-----------------|------------------|
| `metis`   | 32-bit (`int`)  | 32-bit (`float`) |
| `metis64` | 64-bit (`long`) | 32-bit (`float`) |

[docs/design.md](../docs/design.md) explains why `real_t` is 32-bit in both.
GKlib has no type that depends on these widths, so it is compiled once.

## What ships from GKlib

GKlib as a whole is `Apache-2.0 AND LGPL-2.1-or-later AND BSD-3-Clause` (see
`licenses/GKlib/LICENSES.md`). The build links GKlib as a static archive with
one section per function, so only the code METIS calls ends up in the libraries:

- `include/gk_mksort.h` (LGPL-2.1-or-later, glibc-derived sort templates)
  **does ship**, because METIS's own `libmetis/gklib.c` expands it.
- `src/getopt.c` and `src/gkregex.c` (LGPL-2.1-or-later) **do not ship**. CI
  fails if any of their symbols appear in a library.
- The Mersenne Twister in `src/random.c` (BSD-3-Clause) is **not compiled**,
  because `GKRAND` is off. `src/metis_random.c` has our own version of it. Only
  a test compiles GKlib's.

## Thread safety: signals and random numbers

Upstream GKlib keeps two pieces of state in the C library, which is
process-wide and so shared with the .NET runtime and every other thread:

- **Signal handlers.** GKlib traps internal errors by installing `SIGTERM`
  and `SIGABRT` handlers with `signal()` on entry to every METIS call, and
  raising those signals to unwind. That replaces the runtime's own handlers
  during each call. On glibc it also puts them back with System V semantics,
  which drops `SA_SIGINFO` and resets them after one delivery. In a local
  stress test with 8 threads hitting METIS error paths, the unpatched library
  killed the process with `SIGTERM`.
- **Random numbers.** METIS seeds the generator on every call (with 4321 when
  no seed is given), so results are meant to be reproducible. With the C
  library's `rand()`, concurrent calls consume the same sequence. In a local
  test, 238 of 240 seeded partitions run alongside other threads differed from
  the single-threaded result.

`src/gklib_shim.h` is force-included into the GKlib and METIS files that call
`signal()`, `raise()`, `rand()` or `srand()`, directly or through GKlib's
`RandomInRange()` macro. CMake finds them; today these are GKlib's `error.c`,
`random.c`, `gk_util.c` and `csr.c`, and METIS's `meshpart.c`. The header
redirects those calls to thread-local versions in `src/gklib_shim.c` and
`src/metis_random.c`. Errors
still unwind to the METIS function and come back as error codes. Seeded calls
are reproducible on any thread, and the process's signal handlers and `rand()`
sequence are never touched. The upstream files that use the shim are not edited.

The smoke test checks the signal handlers, the `rand()` sequence and seed
reproducibility.

## Same results on every platform

The same call with the same seed gives the same result on all eight RIDs. Two
things made results differ before:

- **Random numbers.** The C library's `rand()` differs per platform, and on
  Windows it only returns 15 bits. The shim's generator is splitmix64 and always
  returns 31 bits. That is also why results do not match other METIS builds,
  unless an option picks their generator (see below).
- **Fused multiply-add.** On arm64, GCC and Clang turn `a*b+c` into one
  instruction that rounds once instead of twice. METIS compares such numbers to
  balance parts, so it made other choices than on x64. `CMakeLists.txt` turns
  this off with `-ffp-contract=off`. MSVC does not do it by default since Visual
  Studio 2022.

`metis_options` checks this on every platform in CI. Two rare differences remain,
because C leaves them to the platform:

- With a very loose imbalance tolerance, a weight limit can be too large for
  `idx_t`: the total weight times the tolerance (1.03 for a `UFACTOR` of 30) is
  over 2^31 in `metis` or 2^63 in `metis64`. `MetisGraph` uses `metis64` for
  totals over 2^31 / 3, so there it takes a tolerance of more than 2.
- K-way partitioning calls the C library's `pow()` once per constraint, and its
  last digit may differ. METIS rounds the result to `float`, which hides that
  except in about one of 25 million combinations of `UFACTOR` and part count.

## Results of other METIS builds

`0005-random-generator-option.patch` adds an option in slot 39 of the options
array, the last one, which METIS does not use. It picks the generator for one
call. The .NET API has it as `RandomGenerator`.

| Value | Generator | Gives the random numbers of |
|-------|-----------|-----------------------------|
| -1, 0 | splitmix64 | only this build |
| 1 | the additive feedback generator of glibc | METIS built on Linux with glibc |
| 2 | the 15-bit linear congruential generator of the Windows C runtime | METIS built on Windows |
| 3 | MT19937-64 | METIS built with `GKRAND` |

They are written from descriptions of the algorithms, keep their state per
thread like the default one, and give the same numbers on every platform.

With the right generator, results are the same as those of other builds for the
same graph and options. The tests in `test/stock` check this in CI with METIS from
the submodule, for about 1900 small graphs, 768 small meshes and a large graph. By
hand, we also compared 1376 calls on linux-x64, on graphs of up to 55,476 vertices:

| Other build, with a 32-bit `idx_t` | Calls with another result |
|------------------------------------|---------------------------|
| METIS from the submodule, unmodified, with glibc's `rand()` or with `GKRAND` | 0 |
| METIS 5.2.1, compiled from the release tag | 0 |
| METIS 5.2.1 from conda-forge (`linux-64`) | 0 |
| METIS from the submodule with `-march=native`, on a CPU with FMA | 153 |
| METIS 5.1.0 from Ubuntu | 1374 |

What makes results differ even with the right generator:

- **METIS 5.1.0.** Version 5.2 changed how METIS visits and matches vertices when it
  makes a graph smaller.
- **Fused multiply-add**, as described above. METIS's own build scripts use
  `-march=native` with GCC, and compilers for arm64 normally fuse too.
- **A 64-bit `idx_t` with a GKlib from before June 2026.** It took two random
  numbers where newer versions take one, so `metis64` gives the results of newer
  versions only.
- **The inputs that our fixes are for** (see below).
- **`ndmetis`** does not use the default options of `METIS_NodeND`. Set
  `MetisOption.IPType` to `MetisInitialPartitioning.Node` to get its results.
- **GKlib's `GKRAND` option had no effect in CMake builds before June 2026.** Such
  builds use the C library's generator.

There is no generator for the `rand()` of macOS and of musl.

## Fixes to METIS

METIS crashes, never returns or gives bad results on some valid inputs. In
.NET, a crash takes the whole process down. The first four files in `patches/` each explain one bug and its fix:

| Patch | Without it |
|-------|------------|
| `0001-ordering-endless-recursion.patch` | `METIS_NodeND` overflows the stack or never returns when one vertex has nearly all the weight, when nearly all vertices weigh 0, or when `UFACTOR` is 1000 or more. |
| `0002-contiguous-empty-part.patch` | `METIS_PartGraphKway` with `CONTIG` reads before the start of an array when a part ends up empty. |
| `0003-ordering-ignores-dropedges.patch` | `METIS_NodeND` with `DROPEDGES` reads out of bounds. The patch makes ordering ignore the option. |
| `0004-64-bit-absolute-value.patch` | `metis64` on Windows drops the upper 32 bits of weight differences, so parts of a graph with large vertex weights end up out of balance. |

Where the first patch steps in, that part of the graph is ordered with minimum
degree instead of nested dissection. A `UFACTOR` just under 1000 still lets
METIS cut off a few vertices at a time, which is very slow on large graphs and
needs stack in proportion to their size; the default for ordering is 200.

Configuring fails if a patch does not apply. The changed lines are marked with
`metis-dotnet:` comments.

## Building locally

```sh
git submodule update --init
cmake -S native -B native/build -DCMAKE_BUILD_TYPE=Release
cmake --build native/build --config Release --parallel
ctest --test-dir native/build -C Release --output-on-failure --parallel 4
cmake --install native/build --config Release --component runtime --prefix native/out --strip
```

## CI

`.github/workflows/native.yml` builds all eight RIDs. `ci.yml` calls it on every
push to `main` and every pull request, and it can be started by hand. Each job
uploads an artifact named `native-<rid>` laid out as
`runtimes/<rid>/native/<files>` plus `licenses/`, ready to merge into the
package. A separate job runs the tests with AddressSanitizer and
UndefinedBehaviorSanitizer, and uploads nothing.

GitHub's own actions do not run in Alpine containers on arm64. So the `linux-musl`
jobs, here and in `ci.yml`, run on the host and only run their scripts in the
container. musl has no symbol versions that show how old a musl a library works
with, so CI also runs the smoke test on Alpine 3.13, the oldest that .NET 8
runs on.

GitHub often has no free Mac, above all no arm64 one. So a single job on an
Intel Mac builds both macOS RIDs as universal binaries, splits them and uploads
them as `native-osx`. An Intel Mac cannot run arm64 code, so the job also
uploads its tests as `tests-osx-arm64`, and the `Test (osx-arm64)` job in
`ci.yml` runs them, along with the .NET tests, on an arm64 Mac. A release still
waits for that job.

## Updating METIS or GKlib

```sh
git -C native/external/METIS fetch --depth 1 origin <commit>
git -C native/external/METIS checkout <commit>
# same for native/external/GKlib, then refresh native/licenses/ if CI says
# the license files changed
```

A new version usually gives other results, so the fingerprints in
`test/options.c` have to be recorded again. The failing tests print the new
ones, which must be the same on every platform.

If a patch no longer applies, check whether upstream fixed the bug and delete
or redo the patch. `metis_regressions`, `metis_options_*` and the same tests for
`metis64` in `ctest` show whether a fix is still needed. Run them with AddressSanitizer, as CI does,
because reads out of bounds do not always fail in a normal build.

Check `metis.h` for changes to the options enum before bumping METIS: the
.NET bindings hard-code the option slot numbers.
