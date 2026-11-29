# bfcs 

> Brainfuck compiler/interpreter in C#


## Brainfuck Compiler in C#

> Targets: CIL and LLVM IR

Build the compiler "BFC" in `release/`
```
cd Compiler
make cil
```

Compile abc.bf and execute
```
./release/BFC abc.bf
```

### LLVM backend

From the repository root, emit LLVM IR and build a native executable with
Clang 15 or newer on a 64-bit target with a C standard library.

```sh
dotnet build Compiler/BFC.csproj
dotnet Compiler/bin/Debug/netcoreapp3.1/BFC.dll --emit-llvm Compiler/test/hello_world.bf > hello.ll
clang -O2 -Wno-override-module hello.ll -o hello
./hello
```

The native executable uses byte I/O and wraps cells modulo 256. End of input
stores 255. The tape grows when a program accesses a new cell on the right.
Accessing a negative cell exits with an error.

### Self-hosted CIL compiler

On Linux, install the .NET 8 SDK and .NET ILAsm for your architecture.
For Linux x64, ILAsm is available in the
[`runtime.linux-x64.Microsoft.NETCore.ILAsm` package](https://www.nuget.org/packages/runtime.linux-x64.Microsoft.NETCore.ILAsm/8.0.0).
Put its `ilasm` executable on `PATH`. Run the following commands from the
repository root, checking that each command succeeds before continuing.

#### Generate compiler.bf

Build the C# generator, then run it and save its standard output.

```sh
dotnet build Bootstrap/Generator/Generator.csproj -c Release
mkdir bootstrap-out
dotnet Bootstrap/Generator/bin/Release/net8.0/Generator.dll > bootstrap-out/compiler.bf
cp Bootstrap/runtimeconfig.json bootstrap-out/
dotnet build Compiler/BFC.csproj
```

[`Bootstrap/Generator/Program.cs`](Bootstrap/Generator/Program.cs) contains a
table of CIL templates. Its `PrintText` method turns each template into
Brainfuck instructions that print that text. `Generate` combines those
instructions with input reading, command matching, and loop-label handling.
Running this C# program writes the complete Brainfuck compiler source to
`compiler.bf`.

When `compiler.bf` later reads `+`, it prints the CIL for loading the current
cell, adding one, and storing it. For `[` and `]`, it emits paired labels and
branches. The original C# BFC runs this generated compiler in stage 1.

#### Stage 1

Run the generated compiler on its own source using the original BFC, then
assemble the CIL it produces.

```sh
DOTNET_ROLL_FORWARD=Major dotnet Compiler/bin/Debug/netcoreapp3.1/BFC.dll   bootstrap-out/compiler.bf < bootstrap-out/compiler.bf > bootstrap-out/stage1.il
ilasm -quiet -exe -output=bootstrap-out/stage1.dll bootstrap-out/stage1.il
```

Stage 1 is complete when both commands succeed and `stage1.dll` exists.

#### Stage 2

Use `stage1.dll` to compile the same Brainfuck source again. The runtime
configuration selects .NET 8 for these generated assemblies.

```sh
dotnet exec --runtimeconfig bootstrap-out/runtimeconfig.json bootstrap-out/stage1.dll   < bootstrap-out/compiler.bf > bootstrap-out/stage2.il
cmp bootstrap-out/stage1.il bootstrap-out/stage2.il
ilasm -quiet -exe -output=bootstrap-out/stage2.dll bootstrap-out/stage2.il
```

Stage 2 is complete when the commands succeed. A successful `cmp` prints
nothing and exits with status 0, confirming byte-for-byte identical CIL.

#### Stage 3

Verify that `stage2.dll` also reproduces the same CIL.

```sh
dotnet exec --runtimeconfig bootstrap-out/runtimeconfig.json bootstrap-out/stage2.dll   < bootstrap-out/compiler.bf > bootstrap-out/stage3.il
cmp bootstrap-out/stage2.il bootstrap-out/stage3.il
```

A successful comparison confirms that the self-compilation output has
stabilized. Finally, use this compiler to build and run a separate program.

```sh
dotnet exec --runtimeconfig bootstrap-out/runtimeconfig.json bootstrap-out/stage2.dll   < Compiler/test/hello_world.bf > bootstrap-out/hello.il
ilasm -quiet -exe -output=bootstrap-out/hello.dll bootstrap-out/hello.il
cp Bootstrap/runtimeconfig.json bootstrap-out/hello.runtimeconfig.json
dotnet bootstrap-out/hello.dll > bootstrap-out/hello.out
printf 'Hello World!\n' > bootstrap-out/hello.expected
cmp bootstrap-out/hello.expected bootstrap-out/hello.out
cat bootstrap-out/hello.out
```

Stage 3 is complete when both comparisons succeed and the program prints
`Hello World!`. To compile another Brainfuck program, replace the input
path and output names in the last block.

The generated compiler supports the eight Brainfuck commands, nested loops,
eight-bit cells, and a tape that grows to the right. Source byte 255 ends
compilation. Generated programs use byte I/O and store 255 at EOF. ILAsm
rejects generated CIL with unmatched brackets.

## Brainfuck Interpreter in C#

Build the interpreter "bfi"
```
cd Interpreter
make
```

Interpret abc.bf
```
make run bf=./abc.bf
```


## Loops and tail calls

The Brainfuck grammar has eight commands and provides no functions or calls.
The CIL backend emits loop conditions and branch targets directly. A closing
bracket branches back within the same generated method, so loop iterations
use constant call-stack space. The CIL `tail.` prefix applies to a method call
in tail position and has no corresponding operation in this grammar.

### Credits in cil code generation
[Brainfuck.NET @nikeee](https://github.com/nikeee/Brainfuck.NET)


### Reference

[brainfuck visualizer@fatiherikli](http://fatiherikli.github.io/brainfuck-visualizer)

[other brainfuck implementations](https://esolangs.org/wiki/Brainfuck_implementations)

[JITBrainfuck@JLChnToZ](https://github.com/JLChnToZ/JITBrainfuck)
