# .NET Cobertura Coverage Table Action

Zero-dependency Node.js 20 GitHub Action that parses one or more .NET Cobertura XML coverage reports, merges line/branch metrics across test projects, and posts (or updates) a sticky Markdown coverage table on Pull Requests as well as `$GITHUB_STEP_SUMMARY`.

## Features

- **Zero external dependencies:** Uses only Node.js built-ins (`node:fs`, `node:path`, global `fetch`).
- **Multi-project merge:** Deduplicates and merges line/branch hits per source file across multiple `coverage.cobertura.xml` reports.
- **PR Changed Files focus:** Queries the GitHub PR Files API to highlight coverage specifically for `.cs` files modified in the PR.
- **Sticky PR Comment:** Uses `<!-- hipcall-dotnet-coverage-report -->` to update a single comment on new commits instead of spamming.
- **Step Summary:** Automatically writes the Markdown report to `$GITHUB_STEP_SUMMARY`.
- **Local Dry-Run:** Test locally without hitting the GitHub API using `--dry-run` or `DRY_RUN=true`.

## Inputs

| Input | Required | Default | Description |
| :--- | :---: | :---: | :--- |
| `cobertura-path` | Yes | — | Path or glob pattern to `coverage.cobertura.xml` file(s) |
| `github-token` | No | `${{ github.token }}` | Token with `pull-requests: write` and `contents: read` |
| `min-coverage-green` | No | `80` | Minimum percentage for 🟢 |
| `min-coverage-yellow` | No | `60` | Minimum percentage for 🟡 |

## Outputs

| Output | Description |
| :--- | :--- |
| `line-coverage` | Total line coverage percentage (e.g. `86.42`) |
| `branch-coverage` | Total branch coverage percentage or `N/A` |
| `lines-covered` | Total covered lines |
| `lines-valid` | Total instrumented lines |

## Usage

```yaml
- name: Publish Coverage Report
  uses: ./.github/actions/dotnet-coverage-table
  with:
    cobertura-path: '**/coverage.cobertura.xml'
    github-token: ${{ github.token }}
    min-coverage-green: 80
    min-coverage-yellow: 60
```

## Local Testing (Dry-Run)

```bash
node .github/actions/dotnet-coverage-table/index.js \
  --dry-run \
  --cobertura-path "**/coverage.cobertura.xml" \
  --changed-files "Hipcall.Sdk/Authentication/HipcallTokenProvider.cs,Hipcall.Sdk/Client/HipcallClient.Factory.cs"
```

You can also use the `DRY_RUN=true` environment variable instead of `--dry-run`.

## Running Action Unit Tests

```bash
node --test .github/actions/dotnet-coverage-table/index.test.js
```
