# CLAUDE.md

Run build, test, format and DB tasks through NUKE: `./build.ps1 <Target>` in PowerShell, `./build.sh <Target>` in Bash (targets in `build/Build.cs`, list them with `--help --no-logo`).
Run `./build.ps1 Check` before reporting a task as done, unless the change only edits Markdown.
Never run `DbReset`; ask the user to run it.
Always ask the user before running `MigrationAdd` or `MigrationApply`.
Name migrations by `docs/migration-naming.md`.
Write test data by `docs/test-data.md`.
Always create a separate branch before committing. Never commit directly to `main`. Use a branch prefix that matches the change type, such as `docs/` for documentation changes.
Commit or push only when the user asks.
Add no code or config comments unless the user asks; put the reason in the commit message, the pull request or the chat. XML doc comments that feed the API documentation are required.
Create a file in the repository only when the user asks for it; keep research and drafts outside the repository.
Before writing a new skill or document, propose its outline and wait for the user's approval.
Write every document, issue, pull request and commit message in English, with Markdown headings in Title Case.
A skill states rules for every case it covers: no decision that belongs to one feature, and no example that names code or documents that do not exist yet.
Track work as GitHub Issues by the `github-issue` skill; create, edit, comment on or close an issue only after the user approves the text.
To continue work in progress, read its issue and the issue's latest comment, which lists what is done and the next steps. Before work stops partway, propose such a comment.
Infrastructure, architecture and storage design live in the `choco-infrastructure` repository, cloned next to this one.
Chat with the user in Vietnamese.
Work in small steps and teach as you go: explain each step briefly, show the proposed design or diff, and wait for approval before writing it, unless the user says to write it.
Integration tests can fail at random while creating test databases (`55006` on `choco_template`, or connection timeouts); rerun once before investigating.
A build that fails on locked DLLs usually means the user is debugging the API in Visual Studio; ask them to stop it.
