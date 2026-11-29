#!/bin/sh
set -eu

if [ "$#" -lt 2 ]; then
    echo "Usage: sh Bootstrap/bootstrap.sh OUTPUT_DIRECTORY SEED_BFC [SEED_ARGUMENTS...]" >&2
    exit 2
fi

here=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)
destination=$(CDPATH= cd -- "$(dirname -- "$1")" && pwd)/$(basename -- "$1")
shift

if [ -e "$destination" ] || [ -L "$destination" ]; then
    echo "Output already exists: $destination" >&2
    exit 2
fi

command -v "${ILASM:-ilasm}" >/dev/null
scratch=$(mktemp -d "$(dirname -- "$destination")/.bootstrap-XXXXXXXX")
trap 'rm -rf -- "$scratch"' EXIT
trap 'exit 1' HUP INT TERM
cp "$here/runtimeconfig.json" "$scratch/"
cp "$here/bfc" "$scratch/"
chmod +x "$scratch/bfc"
dotnet build "$here/Generator/Generator.csproj" -c Release --nologo -v:q \
    --artifacts-path "$scratch/.generator" -o "$scratch/.generator/out" >&2
dotnet "$scratch/.generator/out/Generator.dll" > "$scratch/compiler.bf"
rm -rf -- "$scratch/.generator"
source="$scratch/compiler.bf"

run_stage() {
    dotnet exec --runtimeconfig "$scratch/runtimeconfig.json" "$scratch/$1.dll"
}

assemble() {
    "${ILASM:-ilasm}" -quiet -exe "-output=$scratch/$1.dll" "$scratch/$1.il"
}

printf 'Stage 1: building with the original BFC\n'
"$@" "$source" < "$source" > "$scratch/stage1.il"
assemble stage1
printf 'Stage 1 complete: stage1.dll assembled\n'

printf 'Stage 2: compiling compiler.bf with stage1.dll\n'
run_stage stage1 < "$source" > "$scratch/stage2.il"
cmp "$scratch/stage1.il" "$scratch/stage2.il"
assemble stage2
printf 'Stage 2 complete: stage2.dll assembled and stage1.il matches stage2.il\n'

printf 'Stage 3: checking the self-hosted compiler and a separate program\n'
run_stage stage2 < "$source" > "$scratch/stage3.il"
cmp "$scratch/stage2.il" "$scratch/stage3.il"
"$scratch/bfc" "$here/../Compiler/test/hello_world.bf" -o "$scratch/hello.dll"
dotnet "$scratch/hello.dll" > "$scratch/hello.out"
printf 'Hello World!\n' > "$scratch/hello.expected"
cmp "$scratch/hello.expected" "$scratch/hello.out"
cat "$scratch/hello.out"
printf 'Stage 3 complete: stage2.il matches stage3.il and Hello World passed\n'

mv -T --no-clobber -- "$scratch" "$destination"
if [ -d "$scratch" ]; then
    echo "Output already exists: $destination" >&2
    exit 2
fi
printf 'Bootstrap complete: %s/bfc\n' "$destination"
