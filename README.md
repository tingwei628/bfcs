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

Linux prerequisites: .NET 8 SDK and .NET ILAsm on `PATH`.
[ILAsm for Linux x64](https://www.nuget.org/packages/runtime.linux-x64.Microsoft.NETCore.ILAsm/8.0.0).

Run from the repository root. Stop if a command fails.

`Bootstrap/Generator/Program.cs` writes Brainfuck instructions that print CIL.
The generated source is checked in as [`Bootstrap/bfc.bf`](Bootstrap/bfc.bf).
To regenerate it, build and run the generator.

```sh
dotnet build Bootstrap/Generator/Generator.csproj -c Release
dotnet Bootstrap/Generator/bin/Release/net8.0/Generator.dll > Bootstrap/bfc.bf
```

```mermaid
flowchart TD
    Generator["C# generator: Program.cs"] -->|"build and run"| Source["bfc.bf"]

    subgraph Stage1["Stage 1 — seed"]
        Seed["Original C# BFC runs bfc.bf"] -->|"emits"| IL1["stage1.il"]
        IL1 -->|"ILAsm"| Compiler1["stage1.dll"]
    end
    Source -->|"program to run"| Seed
    Source -->|"source on standard input"| Seed

    subgraph Stage2["Stage 2 — self-compile"]
        Compiler1 -->|"emits"| IL2["stage2.il"]
        IL2 -->|"ILAsm"| Compiler2["stage2.dll"]
    end
    Source -->|"source on standard input"| Compiler1

    subgraph Stage3["Stage 3 — verify"]
        Compiler2 -->|"emits"| IL3["stage3.il"]
        IL1 -.-> Compare["cmp: all three IL files match"]
        IL2 -.-> Compare
        IL3 -.-> Compare
    end
    Source -->|"source on standard input"| Compiler2

    Compiler2 -->|"compiles hello_world.bf and mandelbrot.bf"| SampleIL["sample .il"]
    SampleIL -->|"ILAsm"| SampleDLL["sample .dll"]
    SampleDLL -->|"dotnet"| Output["Compare output with the original BFC"]
```

Every stage reads the same `bfc.bf` source. After stage 1, the generated
compiler assemblies perform the translation. Matching IL verifies reproducible
self-compilation, and matching sample output checks program behavior.

```sh
dotnet build Compiler/BFC.csproj
mkdir bootstrap-out
cp Bootstrap/bfc.bf bootstrap-out/
cp Bootstrap/runtimeconfig.json bootstrap-out/
cd bootstrap-out

# Stage 1: run bfc.bf using the original BFC.
DOTNET_ROLL_FORWARD=Major dotnet ../Compiler/bin/Debug/netcoreapp3.1/BFC.dll bfc.bf < bfc.bf > stage1.il
ilasm -quiet -exe -output=stage1.dll stage1.il
cp runtimeconfig.json stage1.runtimeconfig.json

# Stage 2: use stage1 to compile itself.
dotnet stage1.dll < bfc.bf > stage2.il
cmp stage1.il stage2.il
ilasm -quiet -exe -output=stage2.dll stage2.il
cp runtimeconfig.json stage2.runtimeconfig.json

# Stage 3: confirm identical output from stage2.
dotnet stage2.dll < bfc.bf > stage3.il
cmp stage2.il stage3.il

# Compile Hello World and Mandelbrot, then compare with the original BFC.
for name in hello_world mandelbrot; do
    dotnet stage2.dll < "../Compiler/test/$name.bf" > "$name.il"
    ilasm -quiet -exe "-output=$name.dll" "$name.il"
    cp runtimeconfig.json "$name.runtimeconfig.json"
    dotnet "$name.dll" > "$name.out"
    DOTNET_ROLL_FORWARD=Major dotnet ../Compiler/bin/Debug/netcoreapp3.1/BFC.dll         "../Compiler/test/$name.bf" > "$name.expected"
    cmp "$name.expected" "$name.out"
done
cat hello_world.out
cat mandelbrot.out
```

Each stage completes when its commands succeed. Successful `cmp` commands
print nothing and return 0. The final comparisons verify both sample programs.

The generated compiler uses eight-bit cells, byte I/O, and a tape that grows
rightward. Source byte 255 ends compilation. Generated programs store 255 at
EOF. ILAsm rejects unmatched brackets.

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
