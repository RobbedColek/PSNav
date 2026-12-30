#!/usr/bin/env bash
set -euo pipefail

previous=$(gh api --paginate "repos/$GITHUB_REPOSITORY/releases?per_page=100" |
  jq -sr '[.[][] | select(.draft == false and .prerelease == false and .tag_name != "nightly")]
          | max_by(.published_at) | .tag_name // empty')

range="$GITHUB_SHA"
heading="Included commits"
if [[ -n "$previous" ]]; then
  range="refs/tags/$previous..$GITHUB_SHA"
  heading="Changes since $previous"
fi

url="$GITHUB_SERVER_URL/$GITHUB_REPOSITORY/commit"
commits=$(git log --date-order --abbrev=7 --format="- %s ([\`%h\`]($url/%H))" "$range" --)
printf '## %s\n\n%s\n' "$heading" "${commits:-No new commits.}"
