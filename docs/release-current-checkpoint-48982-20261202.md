# Current 48982 source checkpoint - 2026-12-02

This checkpoint records the current compatible source from `D:/SPT_Install_48982/source` in the existing `local-spt5-assistant-next` history. Its build defaults target EFT 1.3.5.1.48982 at `D:/build`, with the server at `D:/build/SPT_Runtime`. The previous worktree at `D:/SPT-Projects/_spt5_assistant_next` remains intact, including its uncommitted changes.

The snapshot includes the Unity 6 compatibility adapters, the latest extraction and graphics fixes, combat and overlay preparation, opened-container auto pickup, container editor improvements, and removal of artificial feature ceilings. Existing regression projects that were absent from the compatibility copy are retained from the repository baseline. Local maintenance instructions point to the current source and the shared instructions outside the repository.

No new AI spectating or possession implementation is included in this checkpoint. The root README files are unchanged. Credentials, profiles, runtime state, logs and compiled modules are excluded.

## Verification

- Release client build (`esp-cover/Esp.csproj`): passed with 0 errors and 8 warnings (7 core warnings and 1 host warning).
- Release server module build (`gear-admin-module/AdminModule.csproj`): passed with 0 errors and 0 warnings.
- Opened-container auto pickup: 52 checks passed, including compiled native contracts, cancellation boundaries, installed hooks and localization.
- Feature ceilings: 21 checks passed, including large lists, complete history export and values beyond former limits.
- Chat transport and syntax suite: passed.
- Memory access, scans, watchpoints, disassembly, assembler and code-patch suite: passed.
- Staged source and credential review: passed. The CRLF-aware whitespace check passes after removing whitespace on four otherwise empty lines.

Logs and the original worktree diff are retained outside the repository at `D:/SPT_Install_48982/current-commit-20261202`. Compilation and offline tests do not establish in-raid visual or gameplay acceptance; that remains with the user. This checkpoint does not deploy or reload the running game.
