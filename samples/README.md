# Samples

Four small console apps, one for each common use of METIS. Each is a single `Program.cs`.

| Sample | What it shows |
| --- | --- |
| [PartitionGrid](PartitionGrid/Program.cs) | Start here. Splits a grid into equal parts with `PartitionRecursive` and `PartitionKway`, and prints both next to a simple split. |
| [BalanceServers](BalanceServers/Program.cs) | Places services on servers of different sizes. Balances CPU and memory at the same time, and keeps services that talk a lot together. |
| [PartitionMesh](PartitionMesh/Program.cs) | Splits a triangle mesh for parallel computing. Builds the graph from the triangles, keeps every part in one piece, and draws the result as an SVG image. |
| [OrderMatrix](OrderMatrix/Program.cs) | Reorders sparse matrices with `ComputeOrdering`, and counts how much smaller their Cholesky factors get. |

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
