# Samples

Small console apps, each for one use of METIS. Each is a single `Program.cs`.

| Sample | What it shows |
| --- | --- |
| [PartitionGrid](PartitionGrid/Program.cs) | Start here. Splits a grid into equal parts with `PartitionRecursive` and `PartitionKway`, and prints both next to a simple split. |
| [BalanceServers](BalanceServers/Program.cs) | Places services on servers of different sizes. Balances CPU and memory at the same time, and keeps services that talk a lot together. |
| [PartitionMesh](PartitionMesh/Program.cs) | Splits a triangle mesh for parallel computing. Builds the graph from the triangles, keeps every part in one piece, and draws the result as an SVG image. |
| [OrderMatrix](OrderMatrix/Program.cs) | Reorders sparse matrices with `ComputeOrdering`, and counts how much smaller their Cholesky factors get. |
| [PartitionRoads](PartitionRoads/Program.cs) | Splits the real road network of Budapest, from OpenStreetMap, into cells for a route planner. Reads the OSM file, builds the graph, and draws the cells as an SVG map. |

## Run a sample

The samples need the .NET 10 SDK. They use the library in this repository, so first build METIS for your
machine, from the repository root. Replace `linux-x64` with your platform: `win-x64`, `linux-x64`,
`linux-arm64`, `osx-x64` or `osx-arm64`.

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

To use a sample as a starting point for your own app, copy its `Program.cs` into a new console project
and run `dotnet add package Metis.Net`.

## What you get

`BalanceServers` finds a placement that sends 700 of 5790 requests per second between servers. Dealing
the services out in turn sends 4090.

`OrderMatrix` shows that the savings grow with the matrix:

```text
     grid    rows  lower(A)    natural      METIS  saved
  10 x 10     100       280       1009        683    32%
  30 x 30     900      2640      27029      11810    56%
100 x 100   10000     29800    1000099     196315    80%
200 x 200   40000    119600    8000199     982446    88%
```

`PartitionMesh` draws this plate with a hole, split into 6 parts of about 450 triangles each:

<img src="PartitionMesh/mesh.svg" width="400" alt="A square plate with a round hole, made of small triangles and split into 6 coloured parts around the hole">

`PartitionRoads` splits 12194 junctions and 16321 roads in the middle of Budapest into 8 cells. Only 96
roads lead from one cell to another, a quarter of what straight cuts across the map give:

```text
8 cells         roads between cells  junctions on a border  largest cell
Straight lines                  389                    624          1525
METIS                            96                    189          1714
```

<img src="PartitionRoads/roads.svg" width="700" alt="A road map of Budapest in 8 colours, one for each cell. Most of the Danube is a border between cells. Short black lines mark the roads that lead from one cell to another.">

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
