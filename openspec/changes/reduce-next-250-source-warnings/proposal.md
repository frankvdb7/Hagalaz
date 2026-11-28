# Proposal

## Why

The previous cleanup left thousands of C# inspection warnings. Clear at least 250 more from the current solution so new warnings are easier to spot.

## What Changes

- Use Rider and JetBrains InspectCode to locate distinct warnings in tracked C# files.
- Run existing focused tests before each source edit. Add and run focused characterization tests first where coverage is missing.
- Verify a net reduction of at least 250 warnings with matching inspection settings and no newly introduced source warnings.

This pass preserves public contracts and observable behavior. Package upgrades, generated files, and warning suppression are outside its scope.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

None.

## Impact

Tracked C# code and the affected test projects. Stop once the reduction is verified and the affected tests pass.
