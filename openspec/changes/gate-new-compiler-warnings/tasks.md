## 1. Warning gate

- [ ] Verify that Reviewdog's built-in .NET parser receives source-located warnings from the existing solution build and that build errors still fail.
- [ ] Verify that changed-line warnings fail, unchanged-line warnings pass, and annotations point to the correct source files.
- [ ] Verify main and fork PR behavior without elevated token permissions or an additional build.
- [ ] Validate strict OpenSpec and hosted CI, including the existing build and test workflow.
