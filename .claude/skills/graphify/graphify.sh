#!/usr/bin/env bash
# Refreshes the local code map, then runs one Graphify lookup on it. See SKILL.md.
set -euo pipefail

# Pinned: this release's code was read before it was added. The date also holds back newer releases of its libraries.
version="0.9.133"
libraries_before="2026-12-24T00:00:00Z"

case "${1:-}" in
  def|callers|callees|chain|importers|tests|outline|affected|path|explain|query|section|god-nodes) ;;
  *)
    echo "Usage: graphify.sh def|callers|callees|chain|importers|tests|outline|affected|path|explain|query|section|god-nodes ..." >&2
    exit 2
    ;;
esac

cd "$(dirname "${BASH_SOURCE[0]}")/../../.."

graphify() {
  uvx --quiet --exclude-newer "$libraries_before" --from "graphifyy==$version" graphify "$@"
}

# Only changed files are read again. --force lets the map shrink when code was deleted.
if ! log=$(graphify update . --force 2>&1); then
  echo "$log" >&2
  exit 1
fi

graphify "$@"
