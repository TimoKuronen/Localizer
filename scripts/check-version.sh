#!/usr/bin/env bash
# Verifies that a change to the product raises <Version> in Directory.Build.props by one step.
# feature/ branches take the next minor or major version, fix/ branches the next patch version,
# and other branches any of the three. Documentation, test, workflow and script changes need none.
#
# Usage: check-version.sh <base-commit> <branch-name>
set -euo pipefail

base="$1"
branch="$2"
props="Directory.Build.props"

read_version() {
    sed -n 's:.*<Version>\([^<]*\)</Version>.*:\1:p' | tr -d '\r'
}

product_changes="$(git diff --name-only "$base...HEAD" -- . \
    ':(exclude)docs' ':(exclude)samples' ':(exclude)scripts' ':(exclude).github' \
    ':(exclude)*.md' ':(exclude)LICENSE' ':(exclude).gitignore' ':(exclude)*.Tests/*')"

if [ -z "$product_changes" ]; then
    echo "No product changes; the version may stay as it is."
    exit 0
fi

new="$(read_version < "$props")"
if ! [[ "$new" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]]; then
    echo "$props needs a <Version> in major.minor.patch form, found '$new'."
    exit 1
fi

old="$(git show "$(git merge-base "$base" HEAD):$props" | read_version)"
if [ -z "$old" ]; then
    echo "Version $new introduced."
    exit 0
fi

IFS=. read -r major minor patch <<< "$old"
next_major="$((major + 1)).0.0"
next_minor="$major.$((minor + 1)).0"
next_patch="$major.$minor.$((patch + 1))"

case "$branch" in
    feature/*) allowed=("$next_minor" "$next_major") ;;
    fix/*) allowed=("$next_patch") ;;
    *) allowed=("$next_patch" "$next_minor" "$next_major") ;;
esac

for candidate in "${allowed[@]}"; do
    if [ "$new" = "$candidate" ]; then
        echo "Version $old -> $new."
        exit 0
    fi
done

echo "Branch '$branch' changes the product, so the version after $old must be one of: ${allowed[*]}. Found $new."
exit 1
