# Tasks

## 1. Inventory

- [x] 1.1 Capture a fresh warning-level InspectCode baseline from the successful Rider rebuild. Group tracked C# warnings by inspection and owning project. Confirm enough actionable instances to achieve the target.

## 2. Test and fix

- [x] 2.1 For each batch, use Rider to find callers and tests. Run the existing focused tests and add and run tests for missing coverage before editing production code.
- [x] 2.2 Fix each confirmed batch. Repeat its focused tests and check the affected files in Rider for new diagnostics.

## 3. Verify

- [x] 3.1 Rebuild in Rider and repeat the baseline scan. Compare distinct warnings and confirm a net decrease of at least 250 without new source warnings.
- [x] 3.2 Run the affected test projects and review the diff. Record failures, analysis gaps, and any broader checks that could not be verified.
