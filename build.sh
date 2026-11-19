#!/bin/sh
# builds STRAFTH.dll from src (Roslyn straight against the game's dlls)
cd "$(dirname "$0")"
M=$HOME/game/STRAFTAT
CSC=$(ls /usr/lib/dotnet/sdk/*/Roslyn/bincore/csc.dll | head -1)
R=$HOME/mods/refs/STRAFTAT
# the game's dlls come from two partial copies: every dll once, the uploaded copy first
refs=$(ls $M/STRAFTAT_Data/Managed/*.dll $M/BepInEx/core/*.dll $M/BepInEx/plugins/ModMenu/ModMenu.dll $R/STRAFTAT_Data/Managed/*.dll | grep -v Mono.Cecil | awk -F/ '!seen[$NF]++' | sed 's/^/-r:/')
rm -f STRAFTH.dll
dotnet $CSC -nologo -target:library -out:STRAFTH.dll -nostdlib -langversion:10 -unsafe -optimize+ -debug- -nowarn:CS0436,CS1701,CS1702 $refs $(find src -name '*.cs') 2>&1 | grep -E "error|warning CS0(1|2)" | cut -c1-260 | head -40
ls -la STRAFTH.dll 2>/dev/null
