# Project instructions

- Read the task, relevant code and tests before editing. Keep the change within the agreed files and preserve other contributors' work.
- Game rules live in `world/package/runtime/` and must build for C# 9 and .NET Standard 2.1. The experiment runner and its tests use the .NET 10 SDK. Keep gameplay decisions out of the atlas.
- The atlas template is `runner/atlas.html`. The runner embeds the world data and produces standalone HTML in `results/diplomacy/`. The `reports/` directory holds reference output for previous experiments.
- Preserve checkpoint compatibility and deterministic outcomes unless the task specifically changes the simulation rules. Update checks when a change can affect either contract.
- Run the checks relevant to the task from the repository root. Use `./run.ps1 -Test` for routine tests and `./run.ps1 -Seed 42` when you need an atlas for one world. Reserve `./run.ps1 -Check` and its 1,000-world comparison for an explicit simulation experiment. On Windows, `-ToolsDirectory` can point to an existing project tools directory containing the local .NET SDK.
- In a task worktree, use the existing task branch. Report the commit hash, changed files, verification results and remaining issues when handing off.
