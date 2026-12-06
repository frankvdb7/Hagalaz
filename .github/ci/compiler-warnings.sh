#!/usr/bin/env bash
set -euo pipefail

collect() {
    local output=$1 report relative destination
    mkdir -p "$output"
    while IFS= read -r -d '' report; do
        relative="${report#./}"
        destination="$output/$relative"
        mkdir -p "$(dirname "$destination")"
        # Roslyn SARIF includes suppressed and informational diagnostics as well.
        jq '
            if (.runs | type) != "array" or (.runs | length) == 0 then
                error("Missing SARIF runs")
            else
                .runs[].results |= ((. // []) | map(select(
                    (.level // "warning") == "warning" and
                    ((.suppressions // []) | length) == 0
                )))
            end
        ' "$report" > "$destination"
    done < <(find . -path './.nuget' -prune -o -name hagalaz-compiler-warnings.sarif -type f -print0)
    require_reports "$output"
}

require_reports() {
    if [[ ! -d "$1" ]] || [[ -z "$(find "$1" -name hagalaz-compiler-warnings.sarif -type f -print -quit)" ]]; then
        echo "No compiler reports in $1" >&2
        return 1
    fi
}

compare() {
    local baseline=$1 current=$2 report relative previous matched result_count matched_count failed=0
    require_reports "$baseline"
    require_reports "$current"
    matched=$(mktemp --suffix=.sarif)
    trap 'rm -f "$matched"' RETURN
    while IFS= read -r -d '' report; do
        result_count=$(jq '[.runs[].results[]] | length' "$report")
        if [[ "$result_count" == 0 ]]; then
            continue
        fi

        relative="${report#"$current"/}"
        previous="$baseline/$relative"
        if [[ -f "$previous" ]] && [[ "$(jq '[.runs[].results[]] | length' "$previous")" != 0 ]]; then
            Sarif.Multitool match-results-forward "$report" --previous "$previous" --output-file-path "$matched" --log ForceOverwrite
            # A matching failure must not silently become a passing check.
            jq -e 'all(.runs[].results[]; .baselineState == "new" or .baselineState == "unchanged" or .baselineState == "updated" or .baselineState == "absent")' "$matched" > /dev/null
            matched_count=$(jq '[.runs[].results[] | select(.baselineState != "absent")] | length' "$matched")
            if [[ "$result_count" != "$matched_count" ]]; then
                echo "Incomplete comparison for $relative" >&2
                return 1
            fi
        else
            jq '.runs[].results[].baselineState = "new"' "$report" > "$matched"
        fi

        if ! jq -e 'all(.runs[].results[]; .baselineState != "new")' "$matched" > /dev/null; then
            echo "New compiler warnings in $relative:"
            jq -c '.runs[].results[] | select(.baselineState == "new") | {ruleId, message, locations}' "$matched"
            failed=1
        fi
    done < <(find "$current" -name hagalaz-compiler-warnings.sarif -type f -print0)
    return "$failed"
}

case "$1" in
    collect) collect "$2" ;;
    compare) compare "$2" "$3" ;;
    *) echo "Usage: $0 collect OUTPUT | compare BASE CURRENT" >&2; exit 2 ;;
esac
