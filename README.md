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

On Linux, install the .NET 8 SDK and put .NET ILAsm on `PATH`. From the
repository root, build the original BFC and run the bootstrap into a new
directory.

```sh
dotnet build Compiler/BFC.csproj
DOTNET_ROLL_FORWARD=Major sh Bootstrap/bootstrap.sh bootstrap-out \
  dotnet Compiler/bin/Debug/netcoreapp3.1/BFC.dll
```

When you see `Bootstrap complete`, the new compiler is ready. The script has
checked that all three stages emit identical CIL and that the new compiler
can build a separate program that prints `Hello World!`.

Use `bfc` to compile a Brainfuck file, then run the resulting assembly.

```sh
./bootstrap-out/bfc Compiler/test/hello_world.bf -o hello.dll
dotnet hello.dll
```

#### How `Program.cs` creates `compiler.bf`

The bootstrap script builds and runs the C# generator in
[`Bootstrap/Generator/Program.cs`](Bootstrap/Generator/Program.cs), then saves
its standard output as `bootstrap-out/compiler.bf`. To see that step by
itself, run the generator directly.

```sh
dotnet run --project Bootstrap/Generator > compiler.bf
```

The generator uses a table of CIL templates to write the source of
`compiler.bf`. Its `PrintText` method turns each template into Brainfuck
instructions that print that text. When `compiler.bf` later reads a `+`, it
prints the CIL for loading the current cell, adding one, and storing it.
For `[` and `]`, it emits paired labels and branches. The
original BFC runs `compiler.bf` in the first stage. After bootstrapping,
`bfc` uses `stage2.dll` to translate other Brainfuck files and calls ILAsm to
assemble the result.

See the [bootstrap details](Bootstrap/README.md) for ILAsm setup and the
individual stage checks.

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
