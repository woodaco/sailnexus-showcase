#!/usr/bin/env bash
# Provision the three Phase-5 walker identities (Free / Pro / Admin) on the
# RUNNING dev stack and prove each one: docs/history/REFACTOR_PLAN.md S00.
#
#   scripts/dev-walkers.sh            # provision (idempotent) + verify
#   scripts/dev-walkers.sh verify     # verify only, change nothing
#   scripts/dev.sh walkers [verify]   # same, via the dev orchestrator
#
# The dev stack must already be up (scripts/dev.sh start). This script never
# starts, stops or rebuilds a stack.
#
# Identities (all in the Autonomy:QaTestUsers allow-list of
# appsettings.Development.json — the only dev-session gate that is config):
#   walker-free@test.local   no role, no subscription            -> plan "free"
#   walker-pro@test.local    no role, AdminGrant "pro" row        -> plan "pro"
#   walker-admin@test.local  Admin role                           -> plan "admin"
#
# How each step is done, and why:
#   * Sessions come from POST /api/auth/dev-session. It only answers loopback
#     callers (from the host it sees the Docker gateway and returns 404), so
#     every HTTP call is made from INSIDE the backend container against
#     127.0.0.1:7107.
#   * The domain `Users` row is created by the product's own lazy path
#     (IUserService.GetUserIdAsync behind GET /api/alert-subscriptions);
#     dev-session only creates the Identity user.
#   * The Admin role is the one operator action. The plan's route is "the
#     seeded SuperAdmin assigns it in the UI", but the SuperAdmin password is
#     a secret agents may not read, so the equivalent dev-data grant is one
#     idempotent AspNetUserRoles insert run inside the sqlserver container
#     with that container's own SA credential (never printed, never read by
#     this script's caller). Development database only.
#   * The Pro walker's plan goes through the real admin endpoint
#     (PUT /api/admin/subscriptions/users/{id}/plan) called AS the Admin
#     walker, which writes a Source=admin_grant UserSubscriptions row — the
#     same path an operator uses. Walkers never touch Upgrade/Checkout.
#
# Output (gitignored, mode 600) for Playwright walks, per walker:
#   dev-data/walkers/<role>.json          token, refreshToken, /api/auth/me
#   dev-data/walkers/<role>.storage.json  Playwright storageState for the
#                                         frontend origin (auth_token /
#                                         refresh_token / user_data in
#                                         localStorage + auth_token cookie)
# Tokens are dev-only JWTs; re-run the script to refresh them.
#
# Exit status: 0 only when every walker's /api/auth/me matches its bar.

set -euo pipefail

cd "$(dirname "$0")/.."

MODE="${1:-provision}"
case "$MODE" in
    provision|verify) ;;
    *) echo "usage: $0 [provision|verify]" >&2; exit 2 ;;
esac

BACKEND="${SAILNEXUS_BACKEND_CONTAINER:-backend}"
SQL="${SAILNEXUS_SQL_CONTAINER:-sqlserver}"
FRONTEND_ORIGIN="${SAILNEXUS_FRONTEND_ORIGIN:-http://127.0.0.1:3456}"
OUT_DIR="${SAILNEXUS_WALKER_DIR:-dev-data/walkers}"
API="http://127.0.0.1:7107"

FREE_EMAIL="walker-free@test.local"
PRO_EMAIL="walker-pro@test.local"
ADMIN_EMAIL="walker-admin@test.local"

die() { echo "!! $*" >&2; exit 1; }

command -v jq >/dev/null || die "jq is required on the host"

running() {
    [[ "$(docker inspect -f '{{.State.Running}}' "$1" 2>/dev/null || true)" == "true" ]]
}
running "$BACKEND" || die "container '$BACKEND' is not running — start the dev stack first (scripts/dev.sh start)"
if [[ "$MODE" == "provision" ]]; then
    running "$SQL" || die "container '$SQL' is not running"
fi

# The dev stack's backend must be the Development one (dev-session is 404
# anywhere else). The e2e/test stacks use other container names, but a
# mis-set SAILNEXUS_BACKEND_CONTAINER should fail loudly, not quietly.
env_name=$(docker inspect -f '{{range .Config.Env}}{{println .}}{{end}}' "$BACKEND" \
    | sed -n 's/^ASPNETCORE_ENVIRONMENT=//p')
[[ "$env_name" == "Development" ]] || die "'$BACKEND' runs ASPNETCORE_ENVIRONMENT='$env_name', not Development"

# ── HTTP from inside the backend container (loopback) ───────────────────────
# api METHOD PATH [TOKEN] [JSON_BODY] -> prints "<status>\n<body>"
api() {
    local method="$1" path="$2" token="${3:-}" body="${4:-}"
    local args=(-sS -o - -w '\n%{http_code}' -X "$method" "$API$path"
        -H 'Accept: application/json')
    if [[ -n "$token" ]]; then
        args+=(-H "Authorization: Bearer $token")
    fi
    if [[ -n "$body" ]]; then
        # Bearer callers still pass the double-submit CSRF check the same
        # way the SPA does: matching XSRF-TOKEN cookie + header.
        args+=(-H 'Content-Type: application/json'
            -H 'Cookie: XSRF-TOKEN=dev-walkers' -H 'X-XSRF-TOKEN: dev-walkers'
            --data "$body")
    fi
    local raw
    raw=$(docker exec "$BACKEND" curl "${args[@]}") || die "curl inside '$BACKEND' failed for $method $path"
    local status="${raw##*$'\n'}"
    local resp="${raw%$'\n'*}"
    printf '%s\n%s' "$status" "$resp"
}

status_of() { head -n1 <<<"$1"; }
body_of() { tail -n +2 <<<"$1"; }

wait_backend() {
    for _ in $(seq 1 60); do
        if docker exec "$BACKEND" curl -fsS -o /dev/null "$API/api/health/live" 2>/dev/null; then
            return 0
        fi
        sleep 2
    done
    die "backend never answered /api/health/live"
}

# mint EMAIL -> prints the dev-session response body; dies on non-200.
mint() {
    local email="$1" r
    r=$(api POST /api/auth/dev-session "" "$(jq -nc --arg e "$email" '{email:$e}')")
    if [[ "$(status_of "$r")" != "200" ]]; then
        if [[ "$(status_of "$r")" == "404" ]]; then
            die "dev-session 404 for $email — is it in Autonomy:QaTestUsers (appsettings.Development.json)? The backend reloads that file on change; if it was edited before the stack started, restart the backend."
        fi
        die "dev-session for $email -> HTTP $(status_of "$r"): $(body_of "$r" | head -c 400)"
    fi
    body_of "$r"
}

token_of() { jq -r '.data.token // .data.Token // empty' <<<"$1"; }
refresh_of() { jq -r '.data.refreshToken // .data.RefreshToken // empty' <<<"$1"; }
userid_of() { jq -r '.data.user.id // .data.User.Id // empty' <<<"$1"; }

me() {
    local r
    r=$(api GET /api/auth/me "$1")
    [[ "$(status_of "$r")" == "200" ]] || die "/api/auth/me -> HTTP $(status_of "$r")"
    body_of "$r"
}

# Lazily create the domain Users row via the product path.
ensure_domain_user() {
    local r
    r=$(api GET /api/alert-subscriptions "$1")
    [[ "$(status_of "$r")" == "200" ]] || die "GET /api/alert-subscriptions (domain-user provisioning) -> HTTP $(status_of "$r")"
}

# Idempotent Admin role grant for ONE fixed email in the dev Identity DB.
# The email is a literal of this script — no caller input reaches SQL.
grant_admin_role() {
    # shellcheck disable=SC2016  # $MSSQL_SA_PASSWORD expands inside the container
    docker exec -i "$SQL" bash -c '
        tool=/opt/mssql-tools18/bin/sqlcmd; extra=-C
        [[ -x $tool ]] || { tool=/opt/mssql-tools/bin/sqlcmd; extra=; }
        "$tool" -S tcp:127.0.0.1,1433 -U sa -P "$MSSQL_SA_PASSWORD" $extra \
            -d SailboatNexusAuth -b -h -1 -W -i /dev/stdin' <<'SQL' | sed '/^\s*$/d'
SET NOCOUNT ON;
INSERT INTO AspNetUserRoles (UserId, RoleId)
SELECT u.Id, r.Id
FROM AspNetUsers u
CROSS JOIN AspNetRoles r
WHERE u.NormalizedEmail = 'WALKER-ADMIN@TEST.LOCAL'
  AND r.NormalizedName = 'ADMIN'
  AND NOT EXISTS (SELECT 1 FROM AspNetUserRoles ur WHERE ur.UserId = u.Id AND ur.RoleId = r.Id);
SELECT CONCAT('admin-role-rows=', COUNT(*))
FROM AspNetUserRoles ur
JOIN AspNetUsers u ON u.Id = ur.UserId
JOIN AspNetRoles r ON r.Id = ur.RoleId
WHERE u.NormalizedEmail = 'WALKER-ADMIN@TEST.LOCAL' AND r.NormalizedName = 'ADMIN';
SQL
}

write_outputs() {
    local role="$1" session="$2" me_json="$3"
    mkdir -p "$OUT_DIR"
    chmod 700 "$OUT_DIR"
    local token refresh user
    token=$(token_of "$session")
    refresh=$(refresh_of "$session")
    user=$(jq -c '.data' <<<"$me_json")
    (
        umask 077
        jq -n --arg role "$role" --arg token "$token" --arg refresh "$refresh" \
            --argjson me "$user" --arg at "$(date -u +%FT%TZ)" \
            '{role:$role, mintedAt:$at, token:$token, refreshToken:$refresh, me:$me}' \
            >"$OUT_DIR/$role.json"
        jq -n --arg origin "$FRONTEND_ORIGIN" --arg token "$token" --arg refresh "$refresh" \
            --arg user "$user" --arg host "$(sed -E 's#^https?://([^:/]+).*#\1#' <<<"$FRONTEND_ORIGIN")" \
            '{cookies:[{name:"auth_token", value:$token, domain:$host, path:"/", expires:-1,
                        httpOnly:false, secure:false, sameSite:"Strict"}],
              origins:[{origin:$origin, localStorage:[
                  {name:"auth_token", value:$token},
                  {name:"refresh_token", value:$refresh},
                  {name:"user_data", value:$user}]}]}' \
            >"$OUT_DIR/$role.storage.json"
    )
}

# check ROLE ME_JSON -> prints a result row; returns 1 when the bar fails.
check() {
    local role="$1" me_json="$2"
    local roles plan ok=0
    roles=$(jq -r '[.data.roles // [] | .[]] | join(",")' <<<"$me_json")
    plan=$(jq -r '.data.subscription.plan // "?"' <<<"$me_json")
    case "$role" in
        free)  [[ -z "$roles" && "$plan" == "free" ]] || ok=1 ;;
        pro)   [[ -z "$roles" && "$plan" == "pro" ]] || ok=1 ;;
        admin) [[ ",$roles," == *",Admin,"* && "$plan" == "admin" ]] || ok=1 ;;
    esac
    printf '  %-6s %-26s roles=[%s] plan=%s  %s\n' "$role" \
        "$(jq -r '.data.email' <<<"$me_json")" "$roles" "$plan" \
        "$([[ $ok -eq 0 ]] && echo OK || echo FAIL)"
    return "$ok"
}

wait_backend

echo ">> minting dev-sessions"
free_s=$(mint "$FREE_EMAIL")
pro_s=$(mint "$PRO_EMAIL")
admin_s=$(mint "$ADMIN_EMAIL")

if [[ "$MODE" == "provision" ]]; then
    echo ">> provisioning domain user rows (product lazy path)"
    ensure_domain_user "$(token_of "$free_s")"
    ensure_domain_user "$(token_of "$pro_s")"
    ensure_domain_user "$(token_of "$admin_s")"

    echo ">> granting Admin to $ADMIN_EMAIL (dev Identity DB)"
    grant_admin_role | sed 's/^/   /'
    # Roles are baked into the JWT at issue time: re-mint.
    admin_s=$(mint "$ADMIN_EMAIL")

    pro_plan=$(jq -r '.data.subscription.plan // ""' <<<"$(me "$(token_of "$pro_s")")")
    if [[ "$pro_plan" != "pro" ]]; then
        echo ">> granting plan 'pro' to $PRO_EMAIL via the admin endpoint (as $ADMIN_EMAIL)"
        r=$(api PUT "/api/admin/subscriptions/users/$(userid_of "$pro_s")/plan" \
            "$(token_of "$admin_s")" '{"planId":"pro"}')
        [[ "$(status_of "$r")" == "200" ]] \
            || die "admin plan grant -> HTTP $(status_of "$r"): $(body_of "$r" | head -c 400)"
    else
        echo ">> $PRO_EMAIL already on plan 'pro'"
    fi
fi

echo ">> verifying /api/auth/me"
fail=0
for role in free pro admin; do
    case "$role" in
        free) s="$free_s" ;;
        pro) s="$pro_s" ;;
        admin) s="$admin_s" ;;
    esac
    m=$(me "$(token_of "$s")")
    check "$role" "$m" || fail=1
    write_outputs "$role" "$s" "$m"
done

echo ">> sessions written to $OUT_DIR/{free,pro,admin}{.json,.storage.json}"
if [[ "$fail" -ne 0 ]]; then
    [[ "$MODE" == "verify" ]] && echo "!! run without 'verify' to provision" >&2
    exit 1
fi
