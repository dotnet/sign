# Decision records

This folder records significant design decisions for Sign CLI and why they were made. Each record is a short Markdown file that explains the problem, the decision, and the alternatives considered, so that future maintainers and contributors can understand past decisions without searching through pull requests, issues, and other conversations.
## When to write a record

Write a record for each significant design decision, including a decision to decline a proposal. Examples:

- Changes to default signing behavior, including which files are signed.
- Breaking changes to the command-line interface or exit codes.
- Changes to [security assumptions](../security-assumptions.md).
- New direct third-party dependencies that ship with Sign CLI.
- Dependencies on another team's file format or behavior.

Other bug fixes and routine changes do not need a record.

## Conventions

- Name each file `NNNN-name.md`, where `NNNN` is the next unused four-digit number (starting at `0001`) and `name` is a short, lowercase, hyphenated description. For example, `0001-sign-here-and-here-and-here.md`.
- Never reuse or renumber a merged record. If another record takes your number first, use the next unused number before merging.
- Add a record through a pull request. A merged record is a final decision.
- Keep a record to about one page.
- After a record is merged, change it only to correct typos or factual mistakes, or to add links. Do not change the decision. If a later decision changes or reverses it, write a new record that lists the old one under Related, and add this line below the old record's title, using the new record's number and name:

  ```markdown
  Superseded by [NNNN](NNNN-name.md).
  ```

## Template

```markdown
# Short title of the decision

- Date: YYYY-MM-DD (when the decision was made)
- Related: links (optional)

## Problem

What problem prompted this decision? Include evidence, such as issues, reproductions, or test results.

## Decision

What was decided, and why?

## Consequences

How does this decision affect existing users, and what must they do? What trade-offs or risks does it introduce?

## Alternatives considered

What other options were considered, and why were they not chosen?
```
