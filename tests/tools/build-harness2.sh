set -e
# Kullanim: bash tests/tools/build-harness2.sh <scratchpad>
SP="$(cygpath -u "${1:?scratchpad yolu gerekli}")"
cd "$(dirname "$0")/../.."
F="$WINDIR/Microsoft.NET/Framework64/v4.0.30319"
R=()
for d in mscorlib System System.Core System.Drawing System.Windows.Forms System.Management; do R+=("/r:$(cygpath -w "$F/$d.dll")"); done
MSYS_NO_PATHCONV=1 "$F/csc.exe" /nologo /noconfig /nostdlib+ /langversion:5 /codepage:65001 /target:winexe /main:Harness2 /resource:CHANGELOG.md,CHANGELOG.md /resource:CHANGELOG.en.md,CHANGELOG.en.md "${R[@]}" "/out:$(cygpath -w "$SP/harness2.exe")" *.cs 'tests\tools\Harness2.cs' 'tests\tools\FakePlan.cs'
echo derlendi
