CUP
===

CUP.NET is yet another LALR parser generator with a very small footprint.

## Building

It needs the .NET 10 SDK:

    dotnet build CUP.slnx

That makes the generator (`cupgen`) and the runtime its parsers use (`CUP.dll`). To make a parser:

    dotnet bin/Debug/net10.0/cupgen.dll -parser MyParser -symbols MySymbols my.cup

The same grammar always gives the same files, so they can be kept in a repository and compared. `simple_calc/parser.cup` is a small example;
its Windows Forms project, and the older project and solution files here, haven't been moved to .NET 10.
