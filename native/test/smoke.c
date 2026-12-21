/*
 * Smoke test for the native METIS library shipped in the NuGet package.
 *
 * Usage: metis_smoke <path-to-metis-library>
 *
 * Checks that idx_t and real_t have the configured widths, that the library
 * partitions and orders a small grid graph correctly, that seeded calls are
 * reproducible and leave the C library's rand() sequence alone, that internal
 * errors come back as error codes without touching the process's SIGTERM and
 * SIGABRT handlers, and that it exports the whole METIS_* API and nothing from
 * GKlib or METIS internals.
 */
#include <signal.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#include <metis.h>

#if defined(_WIN32)
#include <windows.h>
#else
#include <dlfcn.h>
#endif

static int failures = 0;

#define CHECK(cond, ...)                                                     \
  do {                                                                       \
    if (!(cond)) {                                                           \
      fprintf(stderr, "FAIL (%s:%d): ", __FILE__, __LINE__);                 \
      fprintf(stderr, __VA_ARGS__);                                          \
      fputc('\n', stderr);                                                   \
      failures++;                                                            \
    }                                                                        \
  } while (0)

#define GRID 8
#define NVTXS (GRID * GRID)

static const char *exported[] = {
    "METIS_PartGraphRecursive", "METIS_PartGraphKway",
    "METIS_MeshToDual",         "METIS_MeshToNodal",
    "METIS_PartMeshNodal",      "METIS_PartMeshDual",
    "METIS_NodeND",             "METIS_Free",
    "METIS_SetDefaultOptions",  "METIS_NodeNDP",
    "METIS_ComputeVertexSeparator", "METIS_NodeRefine",
    "METIS_CacheFriendlyReordering",
};

/* Internal names that must stay hidden: GKlib functions and METIS internals
 * (rename.h prefixes them with libmetis__). */
static const char *hidden[] = {
    "gk_malloc", "gk_free", "gk_csr_Create", "gk_strdup",
    "libmetis__Init2WayPartition", "libmetis__SetupGraph",
};

/* Builds the CSR adjacency of a GRID x GRID 4-neighbour grid. */
static void build_grid(idx_t *xadj, idx_t *adjncy) {
  idx_t e = 0;
  for (int r = 0; r < GRID; r++) {
    for (int c = 0; c < GRID; c++) {
      xadj[r * GRID + c] = e;
      if (r > 0) adjncy[e++] = (r - 1) * GRID + c;
      if (c > 0) adjncy[e++] = r * GRID + c - 1;
      if (c < GRID - 1) adjncy[e++] = r * GRID + c + 1;
      if (r < GRID - 1) adjncy[e++] = (r + 1) * GRID + c;
    }
  }
  xadj[NVTXS] = e;
}

static idx_t edge_cut(const idx_t *xadj, const idx_t *adjncy, const idx_t *part) {
  idx_t cut = 0;
  for (idx_t v = 0; v < NVTXS; v++)
    for (idx_t j = xadj[v]; j < xadj[v + 1]; j++)
      if (part[v] != part[adjncy[j]]) cut++;
  return cut / 2;
}

static void check_partition(const char *name, int rc, idx_t nparts, idx_t objval,
                            const idx_t *xadj, const idx_t *adjncy, const idx_t *part) {
  idx_t sizes[16] = {0};
  CHECK(rc == METIS_OK, "%s returned %d", name, rc);
  if (rc != METIS_OK) return;
  for (idx_t v = 0; v < NVTXS; v++) {
    CHECK(part[v] >= 0 && part[v] < nparts, "%s put vertex %ld in part %ld", name,
          (long)v, (long)part[v]);
    if (part[v] >= 0 && part[v] < nparts) sizes[part[v]]++;
  }
  for (idx_t p = 0; p < nparts; p++)
    CHECK(sizes[p] >= NVTXS / nparts - 1 && sizes[p] <= NVTXS / nparts + 1,
          "%s part %ld has %ld vertices", name, (long)p, (long)sizes[p]);
  CHECK(objval == edge_cut(xadj, adjncy, part), "%s reported edge cut %ld, actual %ld",
        name, (long)objval, (long)edge_cut(xadj, adjncy, part));
  /* The optimal 4-way cut of an 8x8 grid is 16; allow METIS some slack. */
  CHECK(objval <= 24, "%s edge cut %ld is too high", name, (long)objval);
  printf("%s: %ld parts, edge cut %ld\n", name, (long)nparts, (long)objval);
}

/* Handlers the test installs before calling METIS, standing in for the .NET
 * runtime's. METIS must leave them exactly as they were. */
#if defined(_WIN32)
static void probe_handler(int sig) { (void)sig; }

static void install_probe(int sig) { signal(sig, probe_handler); }

static int probe_intact(int sig) {
  void (*current)(int) = signal(sig, probe_handler);
  return current == probe_handler;
}
#else
static void probe_action(int sig, siginfo_t *info, void *context) {
  (void)sig; (void)info; (void)context;
}

static void install_probe(int sig) {
  struct sigaction sa;
  memset(&sa, 0, sizeof(sa));
  sigemptyset(&sa.sa_mask);
  sa.sa_sigaction = probe_action;
  sa.sa_flags = SA_SIGINFO | SA_RESTART;
  sigaction(sig, &sa, NULL);
}

static int probe_intact(int sig) {
  struct sigaction sa;
  if (sigaction(sig, NULL, &sa) != 0) return 0;
  return sa.sa_sigaction == probe_action && (sa.sa_flags & SA_SIGINFO) &&
         (sa.sa_flags & SA_RESTART) && !(sa.sa_flags & SA_RESETHAND);
}
#endif

static void check_exports(const char *path) {
#if defined(_WIN32)
  HMODULE lib = LoadLibraryA(path);
#define LOOKUP(name) ((void *)GetProcAddress(lib, name))
#else
  void *lib = dlopen(path, RTLD_NOW | RTLD_LOCAL);
#define LOOKUP(name) dlsym(lib, name)
#endif
  CHECK(lib != NULL, "could not load %s", path);
  if (lib == NULL) return;
  for (size_t i = 0; i < sizeof(exported) / sizeof(exported[0]); i++)
    CHECK(LOOKUP(exported[i]) != NULL, "%s is not exported", exported[i]);
  for (size_t i = 0; i < sizeof(hidden) / sizeof(hidden[0]); i++)
    CHECK(LOOKUP(hidden[i]) == NULL, "internal symbol %s is exported", hidden[i]);
  printf("exports: %u METIS functions visible, internals hidden\n",
         (unsigned)(sizeof(exported) / sizeof(exported[0])));
#undef LOOKUP
}

int main(int argc, char **argv) {
  idx_t xadj[NVTXS + 1], adjncy[4 * NVTXS], part[NVTXS];
  idx_t perm[NVTXS], iperm[NVTXS], seen[NVTXS] = {0};
  idx_t options[METIS_NOPTIONS];
  idx_t nvtxs = NVTXS, ncon = 1, nparts = 4, objval = 0;
  int rc;

  printf("METIS %d.%d.%d, idx_t %d-bit, real_t %d-bit\n", METIS_VER_MAJOR,
         METIS_VER_MINOR, METIS_VER_SUBMINOR, (int)(8 * sizeof(idx_t)),
         (int)(8 * sizeof(real_t)));
  CHECK(8 * sizeof(idx_t) == EXPECTED_IDX_WIDTH, "idx_t is %d-bit, expected %d",
        (int)(8 * sizeof(idx_t)), EXPECTED_IDX_WIDTH);
  CHECK(8 * sizeof(real_t) == EXPECTED_REAL_WIDTH, "real_t is %d-bit, expected %d",
        (int)(8 * sizeof(real_t)), EXPECTED_REAL_WIDTH);

  install_probe(SIGTERM);
  install_probe(SIGABRT);

  build_grid(xadj, adjncy);

  rc = METIS_SetDefaultOptions(options);
  CHECK(rc == METIS_OK, "METIS_SetDefaultOptions returned %d", rc);
  options[METIS_OPTION_NUMBERING] = 0;

  rc = METIS_PartGraphKway(&nvtxs, &ncon, xadj, adjncy, NULL, NULL, NULL, &nparts,
                           NULL, NULL, options, &objval, part);
  check_partition("METIS_PartGraphKway", rc, nparts, objval, xadj, adjncy, part);

  rc = METIS_PartGraphRecursive(&nvtxs, &ncon, xadj, adjncy, NULL, NULL, NULL, &nparts,
                                NULL, NULL, options, &objval, part);
  check_partition("METIS_PartGraphRecursive", rc, nparts, objval, xadj, adjncy, part);

  METIS_SetDefaultOptions(options);
  rc = METIS_NodeND(&nvtxs, xadj, adjncy, NULL, options, perm, iperm);
  CHECK(rc == METIS_OK, "METIS_NodeND returned %d", rc);
  if (rc == METIS_OK) {
    for (idx_t v = 0; v < NVTXS; v++) {
      CHECK(perm[v] >= 0 && perm[v] < NVTXS && iperm[perm[v]] == v,
            "METIS_NodeND perm/iperm are not inverse at %ld", (long)v);
      if (perm[v] >= 0 && perm[v] < NVTXS) seen[perm[v]]++;
    }
    for (idx_t v = 0; v < NVTXS; v++)
      CHECK(seen[v] == 1, "METIS_NodeND perm is not a permutation at %ld", (long)v);
    printf("METIS_NodeND: valid permutation of %ld vertices\n", (long)NVTXS);
  }

  {
    /* nparts = 0 makes the inner METIS_PartGraphKway fail, and
     * METIS_PartMeshNodal then raises GKlib's error signal internally. That
     * must come back as an error code instead of terminating the process. */
    idx_t ne = 2, nn = 4, bad_nparts = 0, mesh_objval = 0;
    idx_t eptr[3] = {0, 3, 6}, eind[6] = {0, 1, 2, 1, 3, 2};
    idx_t epart[2], npart[4];
    rc = METIS_PartMeshNodal(&ne, &nn, eptr, eind, NULL, NULL, &bad_nparts, NULL,
                             NULL, &mesh_objval, epart, npart);
    CHECK(rc != METIS_OK, "METIS_PartMeshNodal with nparts = 0 returned METIS_OK");
    printf("METIS_PartMeshNodal error path: returned %d\n", rc);
  }

  {
    /* The same seed must give the same partition, and METIS must not touch
     * the C library's rand() state that the rest of the process uses. */
    idx_t first[NVTXS], second[NVTXS], three = 3;
    int same = 1, before, after_metis, expected;

    METIS_SetDefaultOptions(options);
    options[METIS_OPTION_SEED] = 12345;
    srand(7);
    before = rand();
    rc = METIS_PartGraphKway(&nvtxs, &ncon, xadj, adjncy, NULL, NULL, NULL, &three,
                             NULL, NULL, options, &objval, first);
    after_metis = rand();
    srand(7);
    CHECK(rand() == before, "rand() is not deterministic in this C library");
    expected = rand();
    CHECK(after_metis == expected, "METIS changed the C library's rand() sequence");

    rc |= METIS_PartGraphKway(&nvtxs, &ncon, xadj, adjncy, NULL, NULL, NULL, &three,
                              NULL, NULL, options, &objval, second);
    CHECK(rc == METIS_OK, "seeded METIS_PartGraphKway failed");
    for (idx_t v = 0; v < NVTXS; v++) same &= first[v] == second[v];
    CHECK(same, "METIS_PartGraphKway with the same seed gave different partitions");
    if (same && after_metis == expected)
      printf("seeded calls: reproducible, C library rand() untouched\n");
  }

  if (probe_intact(SIGTERM) && probe_intact(SIGABRT))
    printf("signal handlers: SIGTERM and SIGABRT untouched\n");
  CHECK(probe_intact(SIGTERM), "METIS changed the process's SIGTERM handler");
  CHECK(probe_intact(SIGABRT), "METIS changed the process's SIGABRT handler");

  if (argc > 1)
    check_exports(argv[1]);
  else
    CHECK(0, "pass the library path to check its exports");

  if (failures) {
    fprintf(stderr, "%d check(s) failed\n", failures);
    return 1;
  }
  printf("all checks passed\n");
  return 0;
}
