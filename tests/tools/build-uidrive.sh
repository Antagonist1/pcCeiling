set -e
# Kullanim: bash tests/tools/build-uidrive.sh <scratchpad>
SP="$(cygpath -u "${1:?scratchpad yolu gerekli}")"
cd "$(dirname "$0")/../.."
F="$WINDIR/Microsoft.NET/Framework64/v4.0.30319"
R=()
for d in mscorlib System System.Core System.Drawing System.Windows.Forms System.Management; do R+=("/r:$(cygpath -w "$F/$d.dll")"); done
MSYS_NO_PATHCONV=1 "$F/csc.exe" /nologo /noconfig /nostdlib+ /langversion:5 /codepage:65001 /target:winexe /main:UiDrive /resource:CHANGELOG.md,CHANGELOG.md /resource:CHANGELOG.en.md,CHANGELOG.en.md "${R[@]}" "/out:$(cygpath -w "$SP/uidrive.exe")" *.cs 'tests\tools\UiDrive.cs' 'tests\tools\FakePlan.cs'
echo derlendi
