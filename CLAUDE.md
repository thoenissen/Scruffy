@AGENTS.md

# Claude Code

- `/squad <issue>` implements a GitHub issue with a lead, an implementer, and a reviewer, up to a finished pull request. The process is in `.claude/commands/squad.md`, the two roles are in `.claude/agents/`.
- In cloud sessions, reach GitHub with `gh api` (REST). `gh issue`, `gh pr`, and GraphQL are refused there.
