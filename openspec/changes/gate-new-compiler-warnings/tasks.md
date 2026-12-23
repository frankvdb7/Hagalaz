## 1. Warning gate

- [ ] Verify that Reviewdog's built-in .NET parser receives source-located warnings from the existing solution build and that build errors still fail.
- [ ] Verify that changed-line warnings fail, unchanged-line warnings pass, and inline PR review comments point to the correct source files.
- [ ] Verify same-repository PRs use `github-pr-review` with job-scoped `pull-requests: write` and forked/read-only bot PRs fall back to `github-pr-annotations` without PATs, `pull_request_target`, or an additional build.
- [ ] Validate strict OpenSpec and hosted CI, including the existing build and test workflow.
