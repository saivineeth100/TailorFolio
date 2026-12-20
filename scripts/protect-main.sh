#!/usr/bin/env bash
# Run explicitly with a repository administrator's GitHub CLI login, never in PR CI.
set -euo pipefail
repo=saivineeth100/TailorFolio
api="repos/$repo"
name="TailorFolio main"

case "${1:---check}" in
  --apply)
    # Create once. Never overwrite an administrator's existing rules or grant bypass.
    existing=$(gh api "$api/rulesets" --paginate --jq '.[].name')
    if ! grep -Fxq "$name" <<<"$existing"; then
      gh api "$api/rulesets" --method POST --silent --input - <<'JSON'
{
  "name": "TailorFolio main",
  "target": "branch",
  "enforcement": "active",
  "bypass_actors": [],
  "conditions": {"ref_name": {"include": ["refs/heads/main"], "exclude": []}},
  "rules": [
    {"type": "deletion"},
    {"type": "non_fast_forward"},
    {"type": "pull_request", "parameters": {
      "required_approving_review_count": 0,
      "require_code_owner_review": false,
      "dismiss_stale_reviews_on_push": false,
      "require_last_push_approval": false,
      "required_review_thread_resolution": true
    }},
    {"type": "required_status_checks", "parameters": {
      "strict_required_status_checks_policy": true,
      "required_status_checks": [{"context": "CI Passed", "integration_id": 15368}]
    }}
  ]
}
JSON
    fi
    ;;
  --check) ;;
  *) echo "Usage: $0 [--check|--apply]" >&2; exit 2 ;;
esac

# Check the effective rules too, since a second ruleset could still require a reviewer.
id=$(gh api "$api/rulesets" --paginate --jq '.[] | select(.name == "TailorFolio main") | .id')
if [[ -z "$id" ]]; then
  echo "Ruleset missing. Run $0 --apply with administrator access after CI Passed succeeds." >&2
  exit 1
fi
gh api "$api/rulesets/$id" | jq -e '
  .enforcement == "active" and .bypass_actors == [] and .target == "branch"
' >/dev/null || { echo "Verify ruleset access, enforcement and bypass permissions." >&2; exit 1; }
gh api "$api/rules/branches/main" | jq -e '
  any(.[]; .type == "deletion") and any(.[]; .type == "non_fast_forward") and
  any(.[]; .type == "required_status_checks" and .parameters.strict_required_status_checks_policy and
    any(.parameters.required_status_checks[]; .context == "CI Passed" and .integration_id == 15368)) and
  any(.[]; .type == "pull_request" and .parameters.required_review_thread_resolution) and
  all(.[] | select(.type == "pull_request").parameters;
    .required_approving_review_count == 0 and .require_code_owner_review == false and
    .require_last_push_approval == false)
' >/dev/null || { echo "Review the active rules for main. The solo policy is not effective." >&2; exit 1; }
echo "Verified main ruleset for $repo. CI Passed is required with zero approvals."
