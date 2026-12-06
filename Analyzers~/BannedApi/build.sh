#!/bin/sh
# 点検の部品（KenChanTools.Checker.BannedApi.dll）を作り直して、パッケージの Analyzers に置く。
# 要る物: .NET SDK（8 以上）。Unity 6000.3 の Roslyn 4.3 で動くよう、Microsoft.CodeAnalysis 3.8 で作る。
set -eu
cd "$(dirname "$0")"
dotnet build -c Release -nologo
cp bin/Release/netstandard2.0/KenChanTools.Checker.BannedApi.dll ../../Analyzers/
echo "置いた: Analyzers/KenChanTools.Checker.BannedApi.dll"
