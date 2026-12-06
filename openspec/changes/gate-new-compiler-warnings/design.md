## Context

The existing CI job restores, builds and tests the solution. A separate duplication check gates new clones.

## Decisions

- The existing build job owns warning collection and enforcement. Capture the normal MSBuild output using `tee` and Bash pipefail; use full paths and disable the terminal logger for Reviewdog's built-in `dotnet` parser.
- Run Reviewdog only for pull requests, using `added` filtering and a warning failure threshold. Use its GitHub PR annotations reporter with read-only pull-request access instead of creating checks or review comments through write APIs.
- Pin the Reviewdog setup action and CLI version. No application changes, extra build, custom matching script, diagnostic report storage or new cache.

## Alternatives

Global warnings-as-errors blocks existing debt. SARIF baseline matching can distinguish historical findings from new ones more accurately, but requires additional storage, matching and potentially another build. Changed-line enforcement is the selected simpler scope.

## Risks

A warning outside added lines is not gated even if introduced indirectly. An existing warning on an edited line may fail. Diagnostics without supported source locations are outside the gate. Verify source path mapping, actual warning rejection and fork permissions in hosted CI.
