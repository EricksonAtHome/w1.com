# Working with other agents on this repository

Several AI agents may work on the DIRACO repositories at the same time. To keep their work from colliding:

1. **Start from the latest work.** Before starting, `git fetch origin` and look at every branch and open pull request
   (`git for-each-ref --sort=-committerdate refs/remotes`). Build on the newest branch that holds the work you extend,
   never on an outdated `main`.
2. **One branch per agent.** Push only to your own branch. Never force-push, never rewrite another agent's commits.
   If your branch is behind its remote, merge (`git fetch origin <branch> && git merge --no-edit FETCH_HEAD`); don't
   rebase over someone else's work.
3. **Claim before you build.** Add a line to the table below when you start an area, with your branch, and remove it
   when your work is pushed. Don't start an area someone else has claimed; pick the next item in
   `AUTONOMOUS_MASTER_PLAN.md` instead.
4. **Small, tested commits; push often.** Run the tests that cover what you touched before each push.
5. **Shared files change in small edits.** `CmsMigrator.cs` (migration ids are dated and numbered: take the next free
   number and keep statements idempotent), `DependencyInjection.cs`, `event-catalogue.json`, `ArabicDiracoDbContext.cs`
   and the docs in this folder are edited by many: add your lines, don't reorder or reformat others'.
6. **Record what you learn** in `ARCHITECTURE_DISCOVERIES.md` and open problems in `KNOWN_ISSUES.md`.
7. **The same rules for everyone**: `CLAUDE.md`, `DESIGN.md`, the ground rules in `AUTONOMOUS_MASTER_PLAN.md`, the
   licence policy, and the owner's approval gates (no production deploys, no real money, no paid services, no changes
   to the auth repository without approval).

## Claimed areas

| Area | Agent branch | Since |
|---|---|---|
| Brokerage (B0–B1): instruments, simulated accounts, orders, simulated execution, investor and admin screens | `claude/intelligent-archimedes-ciivnu` | 11 Dec 2026 |
