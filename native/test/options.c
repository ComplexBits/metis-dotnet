/*
 * Stress test for METIS option combinations.
 *
 * Usage: metis_options <regressions | large>
 *        metis_options <kway | recursive | nodend | mesh> <first round> <last round> [-v]
 *        metis_options compat <generator> [-v]
 *
 * One round runs every combination of the on/off and enum options once. Each
 * case also draws a graph, weights, a part count and the numeric options from a
 * generator seeded with the case number, so a case is the same on every run and
 * platform. Results are checked by rule: parts in range, the reported cut or
 * volume equal to a recount, orderings that are permutations, nodes in the part of
 * one of their elements or the other way around. With 64-bit idx_t, half of the
 * cases have weights that do not fit in 32 bits.
 *
 * "large" runs METIS a few times on a graph with more than 32768 vertices.
 *
 * "compat" runs a part of these cases with one of the generators of other METIS
 * builds (src/metis_random.h). test/stock builds this file with METIS as upstream
 * publishes it, which must give the same results.
 *
 * The same seed has to give the same result on every platform, so every run
 * also compares a fingerprint of all its results with the one in recorded[].
 *
 * A METIS bug usually shows as a crash or a hang, so ctest runs this with a
 * timeout, and CI also runs it with AddressSanitizer. Pass -v to print every
 * case before it runs; the last line is then the case that failed.
 */
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#include <metis.h>

#include "metis_random.h"

/*----------------------------------------------------------------------------
 * Small helpers
 *--------------------------------------------------------------------------*/

static uint64_t rng;
static idx_t weight_unit; /* every weight of a case is a multiple of this */
static idx_t generator = -1; /* of METIS, not of the cases */
static int compat;           /* leave out what METIS cannot do without the patches */

static void seed_case(int number) {
  rng = UINT64_C(0x9E3779B97F4A7C15) * ((uint64_t)number + 1);
  weight_unit = 1;
}

/* A number in [low, high] (xorshift64). C does not say which of two calls in one
 * expression or argument list comes first, and compilers differ, so where the
 * order matters, give each call its own statement. */
static int pick(int low, int high) {
  rng ^= rng << 13;
  rng ^= rng >> 7;
  rng ^= rng << 17;
  return low + (int)((rng >> 11) % (uint64_t)(high - low + 1));
}

static int one_in(int n) { return pick(1, n) == 1; }

/* Weight totals stay below 2^63: units are at most 2^41, and the weights of a
 * case add up to less than 2^22 units. */
static void pick_weight_unit(void) {
#if IDXTYPEWIDTH == 64
  if (!compat && one_in(2)) {
    weight_unit = (idx_t)1 << pick(20, 40);
    weight_unit += pick(0, 1 << 20);
  }
#endif
}

static void *allocate(size_t count, size_t size) {
  void *p = calloc(count ? count : 1, size);
  if (p == NULL) {
    fprintf(stderr, "out of memory in the test\n");
    exit(2);
  }
  return p;
}

#define NEW(type, count) ((type *)allocate((size_t)(count), sizeof(type)))

static void set_default_options(idx_t *options) {
  METIS_SetDefaultOptions(options);
  options[METISNET_OPTION_RANDOM] = generator;
}

/* FNV-1a over everything METIS returned, one number at a time. */
static uint64_t fingerprint = UINT64_C(0xCBF29CE484222325);

static void record(const idx_t *values, int count) {
  int i;
  for (i = 0; i < count; i++)
    fingerprint = (fingerprint ^ (uint64_t)values[i]) * UINT64_C(0x100000001B3);
}

/* Records what a call returned: always the return code, and the result if there is one. */
static void record_result(int rc, idx_t objval, const idx_t *result, int count) {
  idx_t code = rc;
  record(&code, 1);
  if (rc != METIS_OK) return;
  record(&objval, 1);
  record(result, count);
}

/*----------------------------------------------------------------------------
 * Graphs
 *--------------------------------------------------------------------------*/

typedef struct {
  const char *kind;
  int n;
  char *linked; /* n x n matrix, only used while building */
  idx_t *xadj, *adjncy;
  int connected;
} graph;

static void link_vertices(graph *g, int u, int v) {
  if (u != v) g->linked[u * g->n + v] = g->linked[v * g->n + u] = 1;
}

/* Turns the matrix into CSR arrays and finds out if the graph is connected. */
static void finish_graph(graph *g) {
  int n = g->n, u, v, found = 1, next = 0;
  int *queue = NEW(int, n);
  char *seen = NEW(char, n);
  idx_t m = 0;

  for (u = 0; u < n * n; u++) m += g->linked[u];
  g->xadj = NEW(idx_t, n + 1);
  g->adjncy = NEW(idx_t, m);
  for (u = 0, m = 0; u < n; u++) {
    for (v = 0; v < n; v++)
      if (g->linked[u * n + v]) g->adjncy[m++] = v;
    g->xadj[u + 1] = m;
  }
  free(g->linked);
  g->linked = NULL;

  seen[0] = 1;
  while (next < found) {
    idx_t j;
    u = queue[next++];
    for (j = g->xadj[u]; j < g->xadj[u + 1]; j++) {
      v = (int)g->adjncy[j];
      if (!seen[v]) {
        seen[v] = 1;
        queue[found++] = v;
      }
    }
  }
  g->connected = found == n;
  free(queue);
  free(seen);
}

static graph grid(int rows, int columns) {
  graph g = {"grid", 0, NULL, NULL, NULL, 0};
  int r, c;
  g.n = rows * columns;
  g.linked = NEW(char, g.n * g.n);
  for (r = 0; r < rows; r++)
    for (c = 0; c < columns; c++) {
      if (c + 1 < columns) link_vertices(&g, r * columns + c, r * columns + c + 1);
      if (r + 1 < rows) link_vertices(&g, r * columns + c, (r + 1) * columns + c);
    }
  finish_graph(&g);
  return g;
}

static graph star(int n) {
  graph g = {"star", 0, NULL, NULL, NULL, 0};
  int v;
  g.n = n;
  g.linked = NEW(char, n * n);
  for (v = 1; v < n; v++) link_vertices(&g, 0, v);
  finish_graph(&g);
  return g;
}

static graph random_graph(int max_vertices) {
  graph g = {NULL, 0, NULL, NULL, NULL, 0};
  int n, i, j;

  switch (pick(0, 7)) {
  case 0:
    n = pick(1, 4) * max_vertices / 80 + 1;
    return grid(n, pick(2, 20));
  case 1:
    return star(pick(2, max_vertices));
  default:
    break;
  }

  g.n = n = one_in(5) ? pick(1, 12) : pick(13, max_vertices);
  g.linked = NEW(char, n * n);
  switch (pick(0, 5)) {
  case 0:
    g.kind = "ring";
    for (i = 0; i < n; i++) link_vertices(&g, i, (i + 1) % n);
    break;
  case 1:
    g.kind = "path";
    for (i = 0; i + 1 < n; i++) link_vertices(&g, i, i + 1);
    break;
  case 2:
    g.kind = "sparse";
    for (i = 0; i < 3 * n; i++) link_vertices(&g, pick(0, n - 1), pick(0, n - 1));
    break;
  case 3:
    g.kind = "dense";
    for (i = 0; i < n * n / 6; i++) link_vertices(&g, pick(0, n - 1), pick(0, n - 1));
    break;
  case 4:
    g.kind = "cliques";
    for (i = 0; i < n; i++)
      for (j = i - i % 9; j < i; j++) link_vertices(&g, i, j);
    break;
  default:
    g.kind = "isolated";
    for (i = 0; i + 4 < n; i++)
      if ((i / 4) % 3) link_vertices(&g, i, i + 4);
    break;
  }
  finish_graph(&g);
  return g;
}

static void free_graph(graph *g) {
  free(g->xadj);
  free(g->adjncy);
}

/*----------------------------------------------------------------------------
 * Weights
 *--------------------------------------------------------------------------*/

enum { WEIGHTS_NONE, WEIGHTS_EVEN, WEIGHTS_UNEVEN, WEIGHT_KINDS };

/* Uneven weights are mostly zeros and ones with a few very heavy vertices. */
static idx_t *vertex_weights(int count, int kind) {
  idx_t *w;
  int i, v, light = pick(0, 1);
  if (kind == WEIGHTS_NONE) return NULL;
  w = NEW(idx_t, count);
  for (i = 0; i < count; i++) w[i] = weight_unit * (kind == WEIGHTS_EVEN ? pick(1, 100) : light);
  if (kind == WEIGHTS_UNEVEN)
    for (i = pick(0, 3); i > 0; i--) {
      v = pick(0, count - 1);
      w[v] = weight_unit * pick(1, 1000000);
    }
  return w;
}

/* METIS needs edge weights of at least 1, the same in both directions. */
static idx_t *edge_weights(const graph *g) {
  idx_t *w = NEW(idx_t, g->xadj[g->n]), j, k;
  int u;
  for (u = 0; u < g->n; u++)
    for (j = g->xadj[u]; j < g->xadj[u + 1]; j++) {
      idx_t v = g->adjncy[j];
      if (v < u) continue;
      w[j] = weight_unit * pick(1, 50);
      for (k = g->xadj[v]; k < g->xadj[v + 1]; k++)
        if (g->adjncy[k] == u) w[k] = w[j];
    }
  return w;
}

/*----------------------------------------------------------------------------
 * Checks
 *--------------------------------------------------------------------------*/

static int failures;
static char current[512];

static void fail(const char *what, long long got, long long expected) {
  fprintf(stderr, "FAIL %s: %s, got %lld, expected %lld\n", current, what, got, expected);
  failures++;
}

static void check_partition(const graph *g, const idx_t *vsize, const idx_t *adjwgt,
                            idx_t nparts, int volume, idx_t objval, const idx_t *part) {
  long long cut = 0, total_volume = 0;
  char *seen = NEW(char, nparts);
  idx_t j;
  int u;

  for (u = 0; u < g->n; u++)
    if (part[u] < 0 || part[u] >= nparts) {
      fail("part number out of range", part[u], nparts - 1);
      free(seen);
      return;
    }

  for (u = 0; u < g->n; u++) {
    long long others = 0;
    memset(seen, 0, (size_t)nparts);
    seen[part[u]] = 1;
    for (j = g->xadj[u]; j < g->xadj[u + 1]; j++) {
      idx_t p = part[g->adjncy[j]];
      if (p != part[u]) cut += adjwgt ? adjwgt[j] : 1;
      if (!seen[p]) {
        seen[p] = 1;
        others++;
      }
    }
    total_volume += others * (vsize ? vsize[u] : 1);
  }
  free(seen);

  if (volume && objval != total_volume)
    fail("wrong communication volume", objval, total_volume);
  if (!volume && objval != cut / 2) fail("wrong edge cut", objval, cut / 2);
}

static void check_ordering(int n, const idx_t *perm, const idx_t *iperm) {
  char *seen = NEW(char, n);
  int i;
  for (i = 0; i < n; i++) {
    if (perm[i] < 0 || perm[i] >= n || seen[perm[i]] || iperm[perm[i]] != i) {
      fail("not a permutation and its inverse at", i, -1);
      break;
    }
    seen[perm[i]] = 1;
  }
  free(seen);
}

/*----------------------------------------------------------------------------
 * Random cases
 *--------------------------------------------------------------------------*/

/* Takes the next digit of the combination number: 0 to count - 1. */
static int choose(int *combination, int count) {
  int digit = *combination % count;
  *combination /= count;
  return digit;
}

static void set_common(idx_t *options, int *combination) {
  options[METIS_OPTION_CTYPE] = choose(combination, 2) ? METIS_CTYPE_SHEM : METIS_CTYPE_RM;
  options[METIS_OPTION_NO2HOP] = choose(combination, 2);
  options[METIS_OPTION_DROPEDGES] = choose(combination, 2);
  options[METIS_OPTION_SEED] = one_in(2) ? pick(0, 1000) : -1;
  options[METIS_OPTION_NITER] = one_in(2) ? pick(1, 12) : -1;
  if (one_in(3)) options[METIS_OPTION_UFACTOR] = one_in(2) ? pick(1, 50) : pick(50, 3000);
}

static void describe(const char *function, int number, const graph *g, idx_t ncon,
                     idx_t nparts, int weights, const idx_t *options, int verbose) {
  int i, length = snprintf(current, sizeof(current),
                           "%s case %d (%s, %d vertices, ncon %d, nparts %d, weights %d, options",
                           function, number, g->kind, g->n, (int)ncon, (int)nparts, weights);
  for (i = 0; i <= METIS_OPTION_DROPEDGES + 1 && length < (int)sizeof(current) - 16; i++)
    length += snprintf(current + length, sizeof(current) - (size_t)length, " %d", (int)options[i]);
  snprintf(current + length, sizeof(current) - (size_t)length, ")");
  if (verbose) {
    printf("%s\n", current);
    fflush(stdout);
  }
}

#define KWAY_COMBINATIONS (256 * WEIGHT_KINDS)
#define RECURSIVE_COMBINATIONS (32 * WEIGHT_KINDS)
#define NODEND_COMBINATIONS (256 * WEIGHT_KINDS)

/* Returns 1 if METIS found a partition, 0 if it reported an error. */
static int partition_case(int kway, int number, int verbose) {
  int combination = number % (kway ? KWAY_COMBINATIONS : RECURSIVE_COMBINATIONS);
  idx_t options[METIS_NOPTIONS], ncon, nparts, nvtxs, objval = -1, *part;
  idx_t *vwgt, *vsize = NULL, *adjwgt = NULL;
  real_t *tpwgts = NULL, *ubvec = NULL;
  int weights, volume = 0, contiguous = 0, rc, i, c;
  graph g;

  seed_case(number);
  set_default_options(options);
  set_common(options, &combination);
  weights = choose(&combination, WEIGHT_KINDS);
  ncon = choose(&combination, 2) ? pick(2, 4) : 1;
  if (kway) {
    options[METIS_OPTION_IPTYPE] = choose(&combination, 2) ? METIS_IPTYPE_METISRB : METIS_IPTYPE_GROW;
    volume = choose(&combination, 2);
    options[METIS_OPTION_OBJTYPE] = volume ? METIS_OBJTYPE_VOL : METIS_OBJTYPE_CUT;
    contiguous = choose(&combination, 2);
    options[METIS_OPTION_CONTIG] = contiguous;
    options[METIS_OPTION_MINCONN] = choose(&combination, 2);
    if (one_in(4)) options[METIS_OPTION_NIPARTS] = pick(1, 6);
  } else {
    options[METIS_OPTION_IPTYPE] = choose(&combination, 2) ? METIS_IPTYPE_RANDOM : METIS_IPTYPE_GROW;
  }
  if (one_in(2)) options[METIS_OPTION_NCUTS] = pick(1, 4);
  if (compat) contiguous = options[METIS_OPTION_CONTIG] = 0; /* fails if a part gets empty */

  g = random_graph(150);
  nvtxs = g.n;
  nparts = one_in(5) ? pick(1, 2 * g.n) : pick(1, 12);
  pick_weight_unit();
  vwgt = vertex_weights(g.n * (int)ncon, weights);
  if (one_in(2)) adjwgt = edge_weights(&g);
  if (volume && one_in(2)) {
    vsize = NEW(idx_t, g.n);
    for (i = 0; i < g.n; i++) vsize[i] = weight_unit * pick(0, 10);
  }
  if (one_in(3)) {
    tpwgts = NEW(real_t, nparts * ncon);
    for (c = 0; c < ncon; c++) {
      double total = 0;
      for (i = 0; i < nparts; i++) total += tpwgts[i * ncon + c] = (real_t)pick(1, 20);
      for (i = 0; i < nparts; i++) tpwgts[i * ncon + c] = (real_t)(tpwgts[i * ncon + c] / total);
    }
  }
  if (one_in(3)) {
    ubvec = NEW(real_t, ncon);
    for (c = 0; c < ncon; c++) ubvec[c] = (real_t)(1.001 + pick(0, 500) / 1000.0);
  }
  part = NEW(idx_t, g.n);

  describe(kway ? "kway" : "recursive", number, &g, ncon, nparts, weights, options, verbose);
  rc = (kway ? METIS_PartGraphKway : METIS_PartGraphRecursive)(
      &nvtxs, &ncon, g.xadj, g.adjncy, vwgt, vsize, adjwgt, &nparts, tpwgts, ubvec, options,
      &objval, part);

  record_result(rc, objval, part, g.n);
  if (rc == METIS_OK)
    check_partition(&g, vsize, adjwgt, nparts, volume, objval, part);
  else if (rc != METIS_ERROR)
    fail("unexpected return code", rc, METIS_ERROR);
  if (contiguous && !g.connected && rc == METIS_OK)
    fail("contiguous parts of a disconnected graph should be refused", rc, METIS_ERROR);

  free(vwgt);
  free(vsize);
  free(adjwgt);
  free(tpwgts);
  free(ubvec);
  free(part);
  free_graph(&g);
  return rc == METIS_OK;
}

static int ordering_case(int number, int verbose) {
  int combination = number % NODEND_COMBINATIONS;
  idx_t options[METIS_NOPTIONS], nvtxs, *vwgt, *perm, *iperm;
  int weights, rc;
  graph g;

  seed_case(number);
  set_default_options(options);
  set_common(options, &combination);
  weights = choose(&combination, WEIGHT_KINDS);
  options[METIS_OPTION_IPTYPE] = choose(&combination, 2) ? METIS_IPTYPE_NODE : METIS_IPTYPE_EDGE;
  options[METIS_OPTION_RTYPE] = choose(&combination, 2) ? METIS_RTYPE_SEP1SIDED : METIS_RTYPE_SEP2SIDED;
  options[METIS_OPTION_COMPRESS] = choose(&combination, 2);
  options[METIS_OPTION_CCORDER] = choose(&combination, 2);
  options[METIS_OPTION_PFACTOR] = choose(&combination, 2) ? pick(1, 60) : 0;
  if (one_in(2)) options[METIS_OPTION_NSEPS] = pick(1, 4);
  if (compat) {
    options[METIS_OPTION_DROPEDGES] = 0;
    options[METIS_OPTION_UFACTOR] = -1;
    if (weights == WEIGHTS_UNEVEN) weights = WEIGHTS_EVEN;
  }

  /* METIS only dissects graphs of more than 120 vertices. */
  g = random_graph(300);
  nvtxs = g.n;
  pick_weight_unit();
  vwgt = vertex_weights(g.n, weights);
  perm = NEW(idx_t, g.n);
  iperm = NEW(idx_t, g.n);

  describe("nodend", number, &g, 1, 0, weights, options, verbose);
  rc = METIS_NodeND(&nvtxs, g.xadj, g.adjncy, vwgt, options, perm, iperm);
  record_result(rc, 0, perm, g.n);
  if (rc == METIS_OK)
    check_ordering(g.n, perm, iperm);
  else
    fail("unexpected return code", rc, METIS_OK);

  free(vwgt);
  free(perm);
  free(iperm);
  free_graph(&g);
  return rc == METIS_OK;
}

/*----------------------------------------------------------------------------
 * Random meshes
 *--------------------------------------------------------------------------*/

typedef struct {
  const char *kind;
  idx_t ne, nn;
  idx_t *eptr, *eind;
} mesh;

static void add_element(mesh *m, int count, const int *nodes) {
  int i;
  for (i = 0; i < count; i++) m->eind[m->eptr[m->ne] + i] = nodes[i];
  m->eptr[m->ne + 1] = m->eptr[m->ne] + count;
  m->ne++;
}

/* Elements have at least two nodes, because METIS joins smaller ones to
 * themselves in the dual graph. The bindings refuse those. */
static mesh random_mesh(void) {
  mesh m = {NULL, 0, 0, NULL, NULL};
  int rows, columns, count, size, start, r, c, i, j, nodes[8];
  int kind = pick(0, 3);

  rows = pick(1, 10);
  columns = pick(1, 12);
  count = pick(1, 120);
  m.eptr = NEW(idx_t, 2 * rows * columns + count + 1);
  m.eind = NEW(idx_t, 6 * rows * columns + 8 * count);
  switch (kind) {
  case 0:
  case 1:
    m.kind = kind == 0 ? "triangles" : "squares";
    m.nn = (rows + 1) * (columns + 1) + pick(0, 3); /* some nodes are in no element */
    for (r = 0; r < rows; r++)
      for (c = 0; c < columns; c++) {
        int corner = r * (columns + 1) + c;
        int square[4] = {corner, corner + 1, corner + columns + 2, corner + columns + 1};
        int half[3] = {square[2], square[3], square[0]};
        add_element(&m, kind == 0 ? 3 : 4, square);
        if (kind == 0) add_element(&m, 3, half);
      }
    break;
  case 2:
    m.kind = "fan"; /* one node is in every element */
    m.nn = count + 2;
    for (i = 0; i < count; i++) {
      int triangle[3] = {0, i + 1, i + 2};
      add_element(&m, 3, triangle);
    }
    break;
  default:
    m.kind = "mixed";
    m.nn = pick(12, 150);
    for (i = 0; i < count; i++) {
      size = pick(2, 8);
      start = pick(0, (int)m.nn - 12);
      for (j = 0; j < size; j++) nodes[j] = start + pick(0, 11); /* may repeat */
      add_element(&m, size, nodes);
    }
    break;
  }
  return m;
}

static void check_mesh_graph(const graph *g) {
  idx_t j, k;
  int u;
  for (u = 0; u < g->n; u++)
    for (j = g->xadj[u]; j < g->xadj[u + 1]; j++) {
      idx_t v = g->adjncy[j], back = 0;
      if (v < 0 || v >= g->n || v == u) {
        fail("bad neighbour in the graph of a mesh", v, u);
        return;
      }
      for (k = g->xadj[v]; k < g->xadj[v + 1]; k++) back += g->adjncy[k] == u;
      if (back != 1) {
        fail("edges back in the graph of a mesh", back, 1);
        return;
      }
    }
}

/* Every element has to be in the part of one of its nodes, or every node in the
 * part of one of its elements. A node without elements gets -2. */
static void check_other_side(const mesh *m, int dual, const idx_t *epart, const idx_t *npart) {
  char *fits = NEW(char, dual ? m->nn : m->ne), *used = NEW(char, m->nn);
  idx_t e, j, i;
  for (e = 0; e < m->ne; e++)
    for (j = m->eptr[e]; j < m->eptr[e + 1]; j++) {
      idx_t n = m->eind[j];
      used[n] = 1;
      if (epart[e] == npart[n]) fits[dual ? n : e] = 1;
    }
  for (i = 0; i < (dual ? m->nn : m->ne); i++)
    if (dual && !used[i] ? npart[i] != -2 : !fits[i]) {
      fail("not the part of a neighbour", dual ? npart[i] : epart[i], i);
      break;
    }
  free(fits);
  free(used);
}

#define MESH_COMBINATIONS (256 * WEIGHT_KINDS)

static int mesh_case(int number, int verbose) {
  int combination = number % MESH_COMBINATIONS;
  idx_t options[METIS_NOPTIONS], nparts, ncommon, numflag = 0, objval = -1;
  idx_t *vwgt, *vsize = NULL, *epart, *npart;
  int weights, dual, kway, volume = 0, contiguous = 0, rc, i;
  mesh m;
  graph g = {NULL, 0, NULL, NULL, NULL, 0};

  seed_case(number);
  set_default_options(options);
  set_common(options, &combination);
  weights = choose(&combination, WEIGHT_KINDS);
  dual = choose(&combination, 2);
  kway = choose(&combination, 2);
  options[METIS_OPTION_PTYPE] = kway ? METIS_PTYPE_KWAY : METIS_PTYPE_RB;
  if (kway) {
    volume = choose(&combination, 2);
    options[METIS_OPTION_OBJTYPE] = volume ? METIS_OBJTYPE_VOL : METIS_OBJTYPE_CUT;
    contiguous = choose(&combination, 2);
    options[METIS_OPTION_CONTIG] = contiguous;
    options[METIS_OPTION_MINCONN] = choose(&combination, 2);
  }
  if (compat) options[METIS_OPTION_CONTIG] = 0;

  m = random_mesh();
  g.kind = m.kind;
  g.n = (int)(dual ? m.ne : m.nn);
  ncommon = pick(1, 3);
  nparts = pick(1, 12);
  pick_weight_unit();
  vwgt = vertex_weights(g.n, weights);
  if (volume && one_in(2)) {
    vsize = NEW(idx_t, g.n);
    for (i = 0; i < g.n; i++) vsize[i] = weight_unit * pick(0, 10);
  }
  epart = NEW(idx_t, m.ne);
  npart = NEW(idx_t, m.nn);

  describe(dual ? "mesh dual" : "mesh nodal", number, &g, 1, nparts, weights, options, verbose);
  rc = dual ? METIS_MeshToDual(&m.ne, &m.nn, m.eptr, m.eind, &ncommon, &numflag, &g.xadj, &g.adjncy)
            : METIS_MeshToNodal(&m.ne, &m.nn, m.eptr, m.eind, &numflag, &g.xadj, &g.adjncy);
  if (rc != METIS_OK) {
    fail("unexpected return code for the graph of a mesh", rc, METIS_OK);
    exit(1);
  }
  record(g.xadj, g.n + 1);
  record(g.adjncy, (int)g.xadj[g.n]);
  check_mesh_graph(&g);

  rc = dual ? METIS_PartMeshDual(&m.ne, &m.nn, m.eptr, m.eind, vwgt, vsize, &ncommon, &nparts, NULL,
                                 options, &objval, epart, npart)
            : METIS_PartMeshNodal(&m.ne, &m.nn, m.eptr, m.eind, vwgt, vsize, &nparts, NULL, options,
                                  &objval, epart, npart);
  record_result(rc, objval, epart, (int)m.ne);
  record_result(rc, objval, npart, (int)m.nn);
  if (rc == METIS_OK) {
    check_partition(&g, vsize, NULL, nparts, volume, objval, dual ? epart : npart);
    check_other_side(&m, dual, epart, npart);
  } else if (rc != METIS_ERROR) {
    fail("unexpected return code", rc, METIS_ERROR);
  }

  free(vwgt);
  free(vsize);
  free(epart);
  free(npart);
  free(m.eptr);
  free(m.eind);
  METIS_Free(g.xadj);
  METIS_Free(g.adjncy);
  return rc == METIS_OK;
}

/*----------------------------------------------------------------------------
 * Inputs that crashed or hung unpatched METIS 5.2.1
 *--------------------------------------------------------------------------*/

static void order_grid(const char *name, idx_t light, idx_t heavy, idx_t ufactor, idx_t ccorder) {
  graph g = grid(20, 20);
  idx_t options[METIS_NOPTIONS], nvtxs = g.n, vwgt[400], perm[400], iperm[400];
  int i, rc;

  snprintf(current, sizeof(current), "%s, ccorder %d", name, (int)ccorder);
  printf("%s\n", current);
  fflush(stdout);
  for (i = 0; i < 400; i++) vwgt[i] = light;
  vwgt[210] = heavy;
  METIS_SetDefaultOptions(options);
  options[METIS_OPTION_UFACTOR] = ufactor;
  options[METIS_OPTION_CCORDER] = ccorder;
  rc = METIS_NodeND(&nvtxs, g.xadj, g.adjncy, vwgt, options, perm, iperm);
  record_result(rc, 0, perm, g.n);
  if (rc == METIS_OK)
    check_ordering(g.n, perm, iperm);
  else
    fail("unexpected return code", rc, METIS_OK);
  free_graph(&g);
}

static void contiguous_star(idx_t nparts, int volume) {
  graph g = star(14);
  idx_t options[METIS_NOPTIONS], nvtxs = g.n, ncon = 1, objval = 0, part[14];
  int rc;

  snprintf(current, sizeof(current), "contiguous star, %d parts, volume %d", (int)nparts, volume);
  printf("%s\n", current);
  fflush(stdout);
  METIS_SetDefaultOptions(options);
  options[METIS_OPTION_CONTIG] = 1;
  options[METIS_OPTION_OBJTYPE] = volume ? METIS_OBJTYPE_VOL : METIS_OBJTYPE_CUT;
  rc = METIS_PartGraphKway(&nvtxs, &ncon, g.xadj, g.adjncy, NULL, NULL, NULL, &nparts, NULL, NULL,
                           options, &objval, part);
  record_result(rc, objval, part, g.n);
  if (rc == METIS_OK)
    check_partition(&g, NULL, NULL, nparts, volume, objval, part);
  else
    fail("unexpected return code", rc, METIS_OK);
  free_graph(&g);
}

#if IDXTYPEWIDTH == 64
/* metis.h computes 64-bit absolute values with labs(), which is 32-bit on
 * Windows. Bisection then sees no imbalance between weights like these. */
static void balanced_heavy_grid(idx_t nparts) {
  const idx_t unit = (idx_t)1 << 32;
  graph g = grid(20, 20);
  idx_t options[METIS_NOPTIONS], nvtxs = g.n, ncon = 1, objval = 0;
  idx_t vwgt[400], part[400], weights[8] = {0};
  int i, rc;

  snprintf(current, sizeof(current), "weights over 32 bits, %d parts", (int)nparts);
  printf("%s\n", current);
  fflush(stdout);
  for (i = 0; i < 400; i++) vwgt[i] = unit * (1 + i % 3);
  METIS_SetDefaultOptions(options);
  rc = METIS_PartGraphRecursive(&nvtxs, &ncon, g.xadj, g.adjncy, vwgt, NULL, NULL, &nparts, NULL,
                                NULL, options, &objval, part);
  record_result(rc, objval, part, g.n);
  if (rc == METIS_OK) {
    check_partition(&g, NULL, NULL, nparts, 0, objval, part);
    for (i = 0; i < 400; i++) weights[part[i]] += vwgt[i];
    for (i = 0; i < nparts; i++)
      if (weights[i] > unit * 799 / nparts * 103 / 100)
        fail("part too heavy, in units of 2^32", weights[i] / unit, 799 / nparts);
  } else {
    fail("unexpected return code", rc, METIS_OK);
  }
  free_graph(&g);
}
#endif

static void run_regressions(void) {
  idx_t ccorder, nparts;
  for (ccorder = 0; ccorder <= 1; ccorder++) {
    order_grid("ordering with one heavy vertex", 1, 10000, -1, ccorder);
    order_grid("ordering with one vertex that has all the weight", 0, 1, -1, ccorder);
    order_grid("ordering with no weight at all", 0, 0, -1, ccorder);
    order_grid("ordering with ufactor 1000", 1, 1, 1000, ccorder);
    order_grid("ordering with ufactor 3000", 1, 1, 3000, ccorder);
  }
  /* The bad read needs a part that ends up empty. AddressSanitizer reports it. */
  for (nparts = 3; nparts <= 12; nparts++) {
    contiguous_star(nparts, 0);
    contiguous_star(nparts, 1);
  }
#if IDXTYPEWIDTH == 64
  for (nparts = 2; nparts <= 8; nparts++) balanced_heavy_grid(nparts);
#endif
}

/*----------------------------------------------------------------------------
 * A graph with more vertices than a 15-bit random number can reach
 *--------------------------------------------------------------------------*/

#define LARGE_ROWS 200
#define LARGE_COLUMNS 250

/* The matrix that the other graphs are built from would be too big here. */
static graph large_grid(void) {
  graph g = {"large grid", LARGE_ROWS * LARGE_COLUMNS, NULL, NULL, NULL, 1};
  int r, c;
  idx_t m = 0;
  g.xadj = NEW(idx_t, g.n + 1);
  g.adjncy = NEW(idx_t, 4 * g.n);
  for (r = 0; r < LARGE_ROWS; r++)
    for (c = 0; c < LARGE_COLUMNS; c++) {
      int v = r * LARGE_COLUMNS + c;
      if (r > 0) g.adjncy[m++] = v - LARGE_COLUMNS;
      if (c > 0) g.adjncy[m++] = v - 1;
      if (c + 1 < LARGE_COLUMNS) g.adjncy[m++] = v + 1;
      if (r + 1 < LARGE_ROWS) g.adjncy[m++] = v + LARGE_COLUMNS;
      g.xadj[v + 1] = m;
    }
  return g;
}

static void partition_large(int kway, idx_t ncon, idx_t nparts, int volume) {
  graph g = large_grid();
  idx_t options[METIS_NOPTIONS], nvtxs = g.n, objval = 0;
  idx_t *vwgt, *adjwgt, *part = NEW(idx_t, g.n);
  int rc;

  snprintf(current, sizeof(current), "%s, %d vertices, ncon %d, nparts %d, volume %d",
           kway ? "kway" : "recursive", g.n, (int)ncon, (int)nparts, volume);
  printf("%s\n", current);
  fflush(stdout);
  seed_case((int)nparts);
  vwgt = vertex_weights(g.n * (int)ncon, WEIGHTS_EVEN);
  adjwgt = edge_weights(&g);
  set_default_options(options);
  options[METIS_OPTION_SEED] = nparts;
  if (volume) options[METIS_OPTION_OBJTYPE] = METIS_OBJTYPE_VOL;
  rc = (kway ? METIS_PartGraphKway : METIS_PartGraphRecursive)(
      &nvtxs, &ncon, g.xadj, g.adjncy, vwgt, NULL, adjwgt, &nparts, NULL, NULL, options, &objval,
      part);
  record_result(rc, objval, part, g.n);
  if (rc == METIS_OK)
    check_partition(&g, NULL, adjwgt, nparts, volume, objval, part);
  else
    fail("unexpected return code", rc, METIS_OK);
  free(vwgt);
  free(adjwgt);
  free(part);
  free_graph(&g);
}

static void order_large(void) {
  graph g = large_grid();
  idx_t options[METIS_NOPTIONS], nvtxs = g.n, *perm = NEW(idx_t, g.n), *iperm = NEW(idx_t, g.n);
  int rc;

  snprintf(current, sizeof(current), "nodend, %d vertices", g.n);
  printf("%s\n", current);
  fflush(stdout);
  set_default_options(options);
  options[METIS_OPTION_SEED] = 1;
  rc = METIS_NodeND(&nvtxs, g.xadj, g.adjncy, NULL, options, perm, iperm);
  record_result(rc, 0, perm, g.n);
  if (rc == METIS_OK)
    check_ordering(g.n, perm, iperm);
  else
    fail("unexpected return code", rc, METIS_OK);
  free(perm);
  free(iperm);
  free_graph(&g);
}

static void run_large(void) {
  partition_large(1, 1, 7, 0);
  partition_large(1, 1, 64, 1);
  partition_large(1, 3, 24, 0);
  partition_large(0, 1, 13, 0);
  partition_large(0, 2, 5, 0);
  order_large();
}

/*----------------------------------------------------------------------------
 * The generators of other METIS builds
 *--------------------------------------------------------------------------*/

static void run_compat(int verbose) {
  int number;
  compat = 1;
  for (number = 0; number < KWAY_COMBINATIONS; number++) partition_case(1, number, verbose);
  for (number = 0; number < 4 * RECURSIVE_COMBINATIONS; number++) partition_case(0, number, verbose);
  for (number = 0; number < NODEND_COMBINATIONS; number++) ordering_case(number, verbose);
  for (number = 0; number < MESH_COMBINATIONS; number++) mesh_case(number, verbose);
  run_large();
}

/*----------------------------------------------------------------------------
 * Fingerprints
 *--------------------------------------------------------------------------*/

/* The runs of ctest (native/CMakeLists.txt). A run that is not listed here only
 * prints its fingerprint. If METIS, a patch, an option default or a case above
 * changed, replace the lines with the ones that the failing tests print, which
 * have to be the same on every platform. If nothing like that changed, this
 * platform or compiler makes METIS compute something else than the others. */
static const struct {
  int idx_width;
  const char *mode;
  int first, last;
  uint64_t fingerprint;
} recorded[] = {
    {32, "compat", 1, 1, UINT64_C(0x18876287D0D6956A)},
    {32, "compat", 2, 2, UINT64_C(0x0FCE4E8E2A3F4406)},
    {32, "compat", 3, 3, UINT64_C(0x9F57FCB66BAE44A0)},
    {32, "kway", 1, 1, UINT64_C(0x18F9531A10E9EB12)},
    {32, "kway", 2, 2, UINT64_C(0xF6C6C1EC50ECAE7F)},
    {32, "kway", 3, 3, UINT64_C(0x131A40E17A2A0254)},
    {32, "kway", 4, 4, UINT64_C(0xB48919CEBAC68840)},
    {32, "large", 0, 0, UINT64_C(0x63A8856A7430D9B4)},
    {32, "mesh", 1, 4, UINT64_C(0x67C2BC8448D16A5A)},
    {32, "nodend", 1, 4, UINT64_C(0x263364D2521B1D7B)},
    {32, "recursive", 1, 32, UINT64_C(0xB790244D9B71D509)},
    {32, "regressions", 0, 0, UINT64_C(0xA20986DD987C5747)},
    {64, "compat", 1, 1, UINT64_C(0x18876287D0D6956A)},
    {64, "compat", 2, 2, UINT64_C(0x0FCE4E8E2A3F4406)},
    {64, "compat", 3, 3, UINT64_C(0x9F57FCB66BAE44A0)},
    {64, "kway", 1, 1, UINT64_C(0x6F34268317517EB0)},
    {64, "kway", 2, 2, UINT64_C(0x224A1B64487C9DA0)},
    {64, "kway", 3, 3, UINT64_C(0xCE8F9AA14C73D6AC)},
    {64, "kway", 4, 4, UINT64_C(0x2E4167574BF90A3A)},
    {64, "large", 0, 0, UINT64_C(0x63A8856A7430D9B4)},
    {64, "mesh", 1, 4, UINT64_C(0x126B2613FCF1ED3A)},
    {64, "nodend", 1, 4, UINT64_C(0x8D0845B4BBFEFF39)},
    {64, "recursive", 1, 32, UINT64_C(0xD9591A992F72B627)},
    {64, "regressions", 0, 0, UINT64_C(0xB17E2EA80527D48A)},
};

static void check_fingerprint(const char *mode, int first, int last) {
  size_t i;
  printf("fingerprint: {%d, \"%s\", %d, %d, UINT64_C(0x%016llX)},\n", IDXTYPEWIDTH, mode, first,
         last, (unsigned long long)fingerprint);
  for (i = 0; i < sizeof(recorded) / sizeof(recorded[0]); i++)
    if (recorded[i].idx_width == IDXTYPEWIDTH && strcmp(recorded[i].mode, mode) == 0 &&
        recorded[i].first == first && recorded[i].last == last &&
        recorded[i].fingerprint != fingerprint) {
      fprintf(stderr, "FAIL %s: these are not the recorded results (see recorded[] in %s)\n", mode,
              __FILE__);
      failures++;
    }
}

int main(int argc, char **argv) {
  const char *mode = argc > 1 ? argv[1] : "";
  int verbose = argc > 2 && strcmp(argv[argc - 1], "-v") == 0;
  int first = 0, last = 0, size, count, number, solved = 0;

  if (strcmp(mode, "regressions") == 0) {
    run_regressions();
  } else if (strcmp(mode, "large") == 0) {
    run_large();
  } else if (argc > 2 && strcmp(mode, "compat") == 0) {
    first = last = atoi(argv[2]);
    generator = first;
    run_compat(verbose);
  } else if (argc > 3 && (strcmp(mode, "kway") == 0 || strcmp(mode, "recursive") == 0 ||
                          strcmp(mode, "nodend") == 0 || strcmp(mode, "mesh") == 0)) {
    int kway = mode[0] == 'k', ordering = mode[0] == 'n', meshes = mode[0] == 'm';
    size = kway       ? KWAY_COMBINATIONS
           : ordering ? NODEND_COMBINATIONS
           : meshes   ? MESH_COMBINATIONS
                      : RECURSIVE_COMBINATIONS;
    first = atoi(argv[2]);
    last = atoi(argv[3]);
    for (number = (first - 1) * size; number < last * size; number++)
      solved += ordering ? ordering_case(number, verbose)
                : meshes ? mesh_case(number, verbose)
                         : partition_case(kway, number, verbose);
    count = (last - first + 1) * size;
    printf("%s: %d cases, %d solved, %d refused by METIS\n", mode, count, solved, count - solved);
    /* METIS may refuse to make more parts than fit, but not most of the time. */
    if (count <= 0 || solved < count / 2) {
      fprintf(stderr, "FAIL %s: only %d of %d cases gave a result\n", mode, solved, count);
      failures++;
    }
  } else {
    fprintf(stderr, "usage: metis_options <regressions | large>\n"
                    "       metis_options <kway | recursive | nodend | mesh> <first round> <last round> [-v]\n"
                    "       metis_options compat <generator> [-v]\n");
    return 2;
  }
  check_fingerprint(mode, first, last);

  if (failures) {
    fprintf(stderr, "%d check(s) failed\n", failures);
    return 1;
  }
  printf("all checks passed\n");
  return 0;
}
