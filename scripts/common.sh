# Shared by the scripts in this folder.
cd "$(dirname "$0")/.." && ROOT="$PWD"
SETTINGS=ProjectSettings/ProjectSettings.asset
die() { echo "$*" >&2; exit 1; }

EDITOR_VERSION="$(sed -n 's/^m_EditorVersion: //p' ProjectSettings/ProjectVersion.txt)"
for d in "$UNITY_DIR" "$ROOT/../../Editors/$EDITOR_VERSION" "/Applications/Unity/Hub/Editor/$EDITOR_VERSION"; do
  [ -n "$d" ] && [ -x "$d/Unity.app/Contents/MacOS/Unity" ] && { UNITY="$d/Unity.app/Contents/MacOS/Unity"; ANDROID="$d/PlaybackEngines/AndroidPlayer"; break; }
done
[ -n "$UNITY" ] || die "Unity $EDITOR_VERSION was not found. Set UNITY_DIR to its folder."

# Gradle's cache takes many GB. If there is a Gradle folder beside Projects and Editors, it goes there instead of the home folder.
if [ -z "$GRADLE_USER_HOME" ] && [ -d "$ROOT/../../Gradle" ]; then export GRADLE_USER_HOME="$(cd "$ROOT/../../Gradle" && pwd)"; fi

# Runs one build method of DesertBuilder without opening the editor window: build <method> <file it makes>
build() {
  if lsof Temp/UnityLockfile >/dev/null 2>&1; then die "Unity has this project open. Close it first."; fi
  mkdir -p Builds; rm -f "$2"
  echo "Building, about 5 minutes. Details: Builds/build.log"
  "$UNITY" -batchmode -quit -projectPath "$ROOT" -buildTarget Android -executeMethod "DesertBuilder.$1" -logFile Builds/build.log || { grep -E "error CS|Exception|BuildFailed|: error" Builds/build.log | head -10 >&2; die "The build failed."; }
  [ -s "$2" ] || die "The build made no file. See Builds/build.log"
}
