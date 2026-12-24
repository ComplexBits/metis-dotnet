# Samples

Small console apps, each for one use of METIS. Each is a single `Program.cs`, and draws its result as an SVG
image. The images are [below](#what-you-get).

| Sample | What it shows |
| --- | --- |
| [PartitionGrid](PartitionGrid/Program.cs) | Start here. Splits a grid into equal parts with `PartitionRecursive` and `PartitionKway`, and compares both with a simple split. |
| [BalanceServers](BalanceServers/Program.cs) | Places services on servers of different sizes. Balances CPU and memory at the same time, and keeps services that talk a lot together. |
| [PartitionMesh](PartitionMesh/Program.cs) | Splits a triangle mesh for parallel computing with `MetisMesh`, and keeps every part in one piece. |
| [PartitionMesh3D](PartitionMesh3D/Program.cs) | Splits a solid gear, a mesh of tetrahedra, in the two ways that `MetisMesh` has: equal numbers of tetrahedra, or equal numbers of points. |
| [ClusterMesh](ClusterMesh/Program.cs) | Prepares a mesh so that near parts can be drawn finely and far parts coarsely, with no gaps in between, like Nanite in Unreal Engine 5. Splits the triangles into clusters and the clusters into groups. |
| [OrderMatrix](OrderMatrix/Program.cs) | Reorders sparse matrices with `ComputeOrdering`, and counts how much smaller their Cholesky factors get. |
| [PartitionRoads](PartitionRoads/Program.cs) | Splits the real road network of Budapest, from OpenStreetMap, into cells for a route planner. Reads the OSM file, builds the graph, and draws the cells as a map. |
| [PartitionWorld](PartitionWorld/Program.cs) | Splits the world into regions with about a billion people each. Shows how to use `long` when an `int` is too small for the total weight. |

## Run a sample

The samples need the .NET 10 SDK. They use the library in this repository, so first build METIS for your
machine, from the repository root. Replace `linux-x64` with your platform: `win-x64`, `win-arm64`,
`linux-x64`, `linux-arm64`, `osx-x64` or `osx-arm64`. On Alpine Linux, it is `linux-musl-x64` or
`linux-musl-arm64`.

```shell
git submodule update --init
cmake -S native -B native/build -DCMAKE_BUILD_TYPE=Release
cmake --build native/build --config Release --parallel
cmake --install native/build --config Release --component runtime --prefix runtimes/linux-x64/native
```

Then run any of them:

```shell
dotnet run --project samples/PartitionGrid
```

To use a Metis.Net package from nuget.org instead of building METIS, pass its version:

```shell
dotnet run --project samples/PartitionGrid -p:MetisPackageVersion=1.2.3
```

Each sample writes its image to the current folder. To choose another file, add its path after `--`
(`PartitionRoads` takes the path of a map before it):

```shell
dotnet run --project samples/PartitionGrid -- my-grid.svg
```

To use a sample as a starting point for your own app, copy its `Program.cs` into a new console project
and run `dotnet add package Metis.Net`.

## What you get

In these images, every colour is one part. Black marks what lies between parts, and METIS keeps that small.

### PartitionGrid

Splits 384 vertices into 6 parts of about 64 each. Every dot is a vertex, every line is an edge, and the
black lines are the edges that are cut. Slices of the vertex list are just as equal, but cut 160 edges. METIS
cuts 62 or 63:

<img src="PartitionGrid/grid.svg" width="600" alt="The same grid of dots three times, in 6 colours. Slices of the vertex list are long thin stripes with 160 black lines between them. The parts from PartitionRecursive and PartitionKway are compact blocks with 62 and 63 black lines between them.">

### BalanceServers

Places 16 services on one large and two small servers. Every box is a server, and every line joins two
services that talk to each other. The more requests, the thicker the line. Black lines go from one server to
another:

<img src="BalanceServers/servers.svg" width="800" alt="Two placements of the same 16 services in three boxes. Dealt out in turn, thick black lines run between the boxes, for 4090 of 5790 requests per second. Placed by METIS, almost all thick lines stay inside a box, and 700 requests per second go between servers.">

The sample runs METIS with 20 different seeds and keeps the best placement, which sends 700 of 5790 requests
per second between servers. No placement within 10% of every server's share sends less. About half of the
seeds give 2030, and dealing the services out in turn sends 4090.

### PartitionMesh

Draws this plate with a hole, split into 6 parts of about 450 triangles each:

<img src="PartitionMesh/mesh.svg" width="400" alt="A square plate with a round hole, made of small triangles and split into 6 coloured parts around the hole">

### PartitionMesh3D

Splits a gear of 38400 tetrahedra into 8 parts. On the right, the same parts are pulled away from each other, to
show the inside. The black faces are where two parts touch:

<img src="PartitionMesh3D/gear.svg" width="800" alt="A gear with slanted teeth in 8 colours, whole on the left. On the right, its 8 parts are pulled apart, with black faces where they touched each other.">

The image shows the parts from `PartitionDual`. The sample compares them with those from `PartitionNodal`:

```text
8 parts         tetrahedra per part  points per part  faces cut  lines cut
PartitionDual          4773 to 4856     1012 to 1027       1383       2986
PartitionNodal         4782 to 4810     1019 to 1021       2070       2908
```

Each one keeps something else small. `PartitionDual` balances the tetrahedra and cuts few of the faces between
them, for work that is done for every tetrahedron. `PartitionNodal` balances the points and cuts few of the lines
between them, for work that is done for every point. The points of this mesh are spread evenly, so here both
ways balance both.

### ClusterMesh

Makes a rock of 20480 triangles coarser level by level, until one cluster of 78 triangles is left. Every patch
of colour is a cluster of at most 128 triangles:

<img src="ClusterMesh/clusters.svg" width="800" alt="The same rock four times, covered in coloured patches of small triangles: with 20480, 5102 and 1272 triangles, and with small triangles on the left that get larger to the right">

METIS and the sample's own code do different things here:

| Step | Done by |
| --- | --- |
| Split the triangles into clusters with short borders | METIS |
| Gather about 8 neighbouring clusters into each group, again with short borders | METIS |
| Halve the triangles of each group, without changing its outer border | `Simplify` in the sample |
| Choose which clusters to draw for a camera | `Choose` in the sample |

The levels fit together because the outer border of a group is the same before and after it is simplified,
and because `Choose` always switches a whole group at once. Short borders matter, because whatever is on a
border cannot be simplified until the next level, where the groups are different. The sample checks its
mixed mesh, and fails if a triangle side has no neighbour.

This is a small version of the idea in the
[Nanite talk from SIGGRAPH 2021](https://advances.realtimerendering.com/s2021/Karis_Nanite_SIGGRAPH_Advances_2021_final.pdf).
It keeps only positions, without normals or textures, and needs a mesh whose neighbouring triangles share
their points. It does not include a renderer.

### OrderMatrix

Solving equations with a sparse matrix often starts with its Cholesky factor L, which has more nonzeros than
the matrix itself. How many more depends on the order of the rows. Here every cell of a 10 x 10 grid is a row
of the matrix, and the number is its place in the order. Below each grid are the nonzeros of L. The dark ones
are also in the matrix, and the light ones are only in L:

<img src="OrderMatrix/factor.svg" width="640" alt="Left: a grid numbered row by row, and its factor with 1009 nonzeros, which fill a whole band. Right: a grid numbered by METIS, with a blue half, an orange half and a black line of cells between them, and its factor with 683 nonzeros. The part of the factor where the orange rows meet the blue columns is empty.">

METIS numbers the blue half first, then the orange half, and the black cells between them last. The two halves
do not touch, so L stays empty where the orange rows meet the blue columns. In a larger matrix, METIS splits
the halves again in the same way, so the savings grow with the matrix:

```text
     grid    rows  lower(A)    natural      METIS  saved
  10 x 10     100       280       1009        683    32%
  30 x 30     900      2640      27029      11810    56%
100 x 100   10000     29800    1000099     196315    80%
200 x 200   40000    119600    8000199     982446    88%
```

### PartitionRoads

Splits 12194 junctions and 16321 roads in the middle of Budapest into 8 cells. Only 96 roads lead from one
cell to another, a quarter of what straight cuts across the map give:

```text
8 cells         roads between cells  junctions on a border  largest cell
Straight lines                  389                    624          1525
METIS                            96                    189          1714
```

<img src="PartitionRoads/roads.svg" width="700" alt="A road map of Budapest in 8 colours, one for each cell. Much of the Danube is a border between cells. Short black lines mark the roads that lead from one cell to another.">

The black lines are the roads between cells. METIS does not know about the Danube, but uses much of it as a
border, because few bridges cross it. Route planners use such cells to skip most of the map: they compute
the routes between the border junctions of each cell in advance, and look at single streets only near the
start and the end. The sample makes the cells, but does not plan routes.

To split another city, download its `.osm.gz` file from [BBBike](https://download.bbbike.org/osm/bbbike/).
This is Vienna, a download of about 210 MB:

```shell
curl -O https://download.bbbike.org/osm/bbbike/Wien/Wien.osm.gz
dotnet run --project samples/PartitionRoads -- Wien.osm.gz wien.svg
```

The map data is © [OpenStreetMap contributors](https://www.openstreetmap.org/copyright), under the
[Open Database License](https://opendatacommons.org/licenses/odbl/1-0/) and not the license of this
repository. [budapest.osm.LICENSE.txt](PartitionRoads/budapest.osm.LICENSE.txt) says where it comes from.

### PartitionWorld

Splits the world into 8 regions with about a billion people each. Every degree of longitude and latitude is
a vertex, and its weight is the number of people who live there. METIS looks for short borders, and borders at
sea or where nobody lives cost almost nothing:

<img src="PartitionWorld/world.svg" width="800" alt="A world map in 8 colours, one for each region. North and South America together are one region, and most of India is another. Below the map, a bar shows the regions side by side, 8,031,924,024 people in total. A mark in the third region shows where an int ends, at 2,147,483,647.">

No vertex weighs more than 39 million, but all together weigh 8 billion, and an `int` ends at 2.1 billion. So
this graph needs the 64-bit version of METIS, which is also in the package. There are two ways to use it:

- `MetisGraph` picks the version itself. Give `long` weights to `MetisGraphBuilder` or `MetisGraph.FromCsr`.
- `MetisNative` runs the 64-bit version when its arrays are `long`. The sample calls it with both types:

```text
MetisNative with int arrays:  The vwgt total is 8031924024, which does not fit in a 32-bit idx_t. (Parameter 'vwgt')
MetisNative with long arrays: Ok, the same regions
```

This graph has large weights, but only 64800 vertices. A graph with more than about a billion edges does
not fit in .NET arrays at all. [64-bit integers](../README.md#64-bit-integers) says what to do then.

The population data is from [Kontur](https://data.humdata.org/dataset/kontur-population-dataset-22km), under
[CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) and not the license of this repository.
[population.LICENSE.txt](PartitionWorld/population.LICENSE.txt) says how it was changed.
