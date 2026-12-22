#!/usr/bin/env bash
# The Slim Todo Reference App smoke lane, run by verify.sh and runnable on its own.
#
#   bash apps/smoke/TodoReference/run-smoke.sh
#
# The lane proves four things in order: the generated files match the records,
# the backend builds with the LiteSpec analyzers at 0 warnings and 0 errors,
# the booting HTTP, OpenAPI, and outbox smoke tests pass, and the generated
# frontend TypeScript passes a strict check. The first failing step stops the
# lane and exits nonzero, so verify.sh reports the todo-smoke step as failed.
set -euo pipefail
cd "$(git rev-parse --show-toplevel)" || exit 2

step() {
  local name="$1"; shift
  printf '== %s ==\n' "$name"
  "$@"
}

step sync-check dotnet run --project apps/cli/src/LiteSpec.Cli --no-build -- sync --root apps/smoke/TodoReference --check
step build dotnet build apps/smoke/TodoReference/apps/api/TodoReference.slnx
step smoke-tests dotnet test --project apps/smoke/TodoReference/apps/api/tests/TodoReference.SmokeTests/TodoReference.SmokeTests.csproj --no-build

# The strict TypeScript check runs a compiler from a repository-local install:
# the web app's own install first, then the eslint-plugin and registry installs
# in this repository. The lane never falls back to a global tsc, so a missing
# repository-local compiler fails the lane instead of skipping the check.
tsc_bin=""
for candidate in \
  apps/smoke/TodoReference/apps/web/node_modules/.bin/tsc \
  apps/eslint-plugin/node_modules/.bin/tsc \
  apps/registry/node_modules/.bin/tsc; do
  if [ -x "$candidate" ]; then
    tsc_bin="$candidate"
    break
  fi
done
if [ -z "$tsc_bin" ]; then
  printf 'FAIL: no repository-local tsc compiler found under apps/smoke/TodoReference/apps/web/node_modules, apps/eslint-plugin/node_modules, or apps/registry/node_modules. Run pnpm install --frozen-lockfile from the repository root and retry.\n' >&2
  exit 1
fi

step strict-typescript-check "$tsc_bin" --noEmit -p apps/smoke/TodoReference/apps/web/tsconfig.json
