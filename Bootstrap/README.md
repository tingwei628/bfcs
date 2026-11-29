# Self-hosted CIL compiler

The existing C# BFC runs the seed. The generated `compiler.bf` reads
Brainfuck from standard input and emits CIL on standard output. The packaged
`bfc` opens the input file and calls the .NET IL Assembler (`ilasm`) to
produce a runnable assembly. The compilation path uses the Brainfuck compiler
built during bootstrapping.

## Build and check the stages

On Linux, install the .NET 8 SDK and the .NET IL Assembler. The C# generator
produces `compiler.bf` during bootstrapping.
Use the .NET ILAsm binary for the host architecture, such as the
[`runtime.linux-x64.Microsoft.NETCore.ILAsm` NuGet package](https://www.nuget.org/packages/runtime.linux-x64.Microsoft.NETCore.ILAsm/8.0.0).
Put `ilasm` on `PATH` or set `ILASM` to its path. From the repository root:

```sh
sh Bootstrap/bootstrap.sh ./bootstrap-out ./Compiler/release/BFC
```

If running the seed with the .NET 8 SDK, build it first and enable major
runtime roll-forward for its .NET Core 3.1 target:

```sh
dotnet build Compiler/BFC.csproj
DOTNET_ROLL_FORWARD=Major sh Bootstrap/bootstrap.sh ./bootstrap-out \
    dotnet Compiler/bin/Debug/netcoreapp3.1/BFC.dll
```

The output directory must be new. The script publishes it after all checks
pass and exits nonzero on failure.

| Printed milestone | What passed |
| --- | --- |
| `Stage 1 complete` | The original BFC ran `compiler.bf` on its own source, and ILAsm built `stage1.dll`. |
| `Stage 2 complete` | `stage1.dll` generated the same CIL, and ILAsm built `stage2.dll`. |
| `Stage 3 complete` | `stage2.dll` reproduced the CIL again. It also compiled a separate Brainfuck program that printed exactly `Hello World!`. |
| `Bootstrap complete` | The verified compiler and all three CIL files are in the output directory. |

## Compile a Brainfuck program

```sh
./bootstrap-out/bfc Compiler/test/hello_world.bf -o hello.dll
dotnet hello.dll
./bootstrap-out/bfc --emit-il Compiler/test/hello_world.bf
```

The compiler supports all eight Brainfuck commands, nested loops, a tape that
grows to the right, and eight-bit cells. Programs use byte input and output.
Source input treats byte 255 as EOF, which works for ASCII and UTF-8 source
files. In assembly output mode, unmatched brackets are rejected by ILAsm.
EOF in a generated program is stored as 255.
