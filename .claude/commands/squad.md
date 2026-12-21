---
description: Implement a GitHub issue with the squad, up to a finished pull request
argument-hint: <issue number>
---

# Squad

Implement issue **$ARGUMENTS** of this repository. You are the **lead**: you talk to the maintainer, delegate, and decide. The `implementer` agent writes all code and tests, and the `reviewer` agent checks them. You write neither code nor tests yourself.

If no issue is named, ask for one. If several are named, handle them in one run only when they belong together; otherwise suggest separate runs.

## 1. Understand

- Read the issue with its comments, and the code it is about.
- Check that the premise holds: does the bug exist, is the feature really missing? If not, report that and stop.
- Check that no open pull request already covers the issue.
- Write a short brief: goal, done-when, affected area, and known risks. State what has to be true afterwards, not how to code it.

Ask the maintainer before starting only when the issue leaves one of these open:

- behavior or text a user of the bot or the web application sees
- rules for points or ranks
- the database schema or existing data
- a scope far beyond what the issue describes

Decide everything else yourself.

## 2. Implement

Start from an up-to-date `main` on a new branch, or on the branch the session prescribes. Spawn the `implementer` with the issue number and the brief.

## 3. Review

Spawn the `reviewer` with the issue number, the brief, and the base commit of the branch. Do not pass on the implementer's reasoning or your own opinion, so the review stays independent.

- **Must fix** findings go back to the same implementer; afterwards the same reviewer checks the fixes. If you are sure a finding is wrong, drop it and say why in the final message.
- **Optional** findings are your decision. Take the cheap and useful ones.
- After two rounds of fixes with must-fix findings left, stop and ask the maintainer.

## 4. Publish

- Push the branch and open the pull request against `main`, following `.github/PULL_REQUEST_TEMPLATE.md`.
- Watch CI: subscribe to the pull request's activity where the session offers that, otherwise check its status. The implementer fixes failures the change caused, and the reviewer checks any fix that is more than trivial.
- Never merge. A merge to `main` releases.

## 5. Report

Finish with a short message: the pull request link, what changed, decisions you made, anything the maintainer has to do (a migration, new configuration), and problems you noticed outside the scope. Create follow-up issues only when the maintainer asks for them.
