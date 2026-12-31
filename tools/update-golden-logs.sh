#!/usr/bin/env bash
# Overwrites the golden logs with the current behavior of the core (ADR 0008). Review the difference before a commit:
# it is the change in the rules that the players will see.
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
# The tests write the logs first and then check them.
LIGHTHOUSES_REWRITE_GOLDEN_LOGS=1 dotnet test "$root/dotnet/Lighthouses.Replay.Tests" --configuration Release --filter "FullyQualifiedName~GoldenLogTests"
git -C "$root" --no-pager status --short -- '*.jsonl'
