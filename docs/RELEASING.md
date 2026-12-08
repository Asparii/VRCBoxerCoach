# Releasing

Releases are automatic. Merging to a branch is the release.

| Branch | Produces | GitHub release | In-app channel |
| --- | --- | --- | --- |
| `beta` | `v1.5.0-beta.3` | Pre-release | Beta |
| `main` | `v1.5.0` | Latest release | Main (stable) |

CI (`.github/workflows/ci.yml`) does four things in order:

1. Builds every project (so an app that doesn't compile is caught here) and runs the tests.
2. Lets semantic-release pick the version and create the tag and GitHub release.
3. Builds the app from that tag and attaches the Velopack installer and update files to the release.
4. After a stable release, moves `beta` up to it.

Installed apps pick up updates on their own. No secrets or paid services are involved; CI uses only the built-in `GITHUB_TOKEN`.

## One-time setup

1. **Create the repo.** From the project folder (needs `git` and `gh`, logged in):

   ```powershell
   git init -b main
   curl.exe -L -o LICENSE https://www.gnu.org/licenses/gpl-3.0.txt
   git add .
   git commit -m "chore: initial project setup"   # chore: = no release yet
   gh repo create Asparii/VRCBoxerCoach --public --source . --push
   git switch -c beta
   git push -u origin beta
   ```

2. **Settings → General → Pull Requests:**
   - "Allow merge commits": **on** (promoting `beta` → `main` must be a merge commit).
   - "Allow squash merging": on (optional, for feature PRs).
   - "Automatically delete head branches": **off**, otherwise merging the promotion PR deletes `beta`.
   - "Allow auto-merge": **on**. PRs into `beta` then merge themselves once the `test` check passes (DESIGN.md D33).
3. **Settings → Actions → General:**
   - Workflow permissions: **Read repository contents**.
   - Tick **"Allow GitHub Actions to create and approve pull requests"**. This is used for the `main` → `beta` PR after a hotfix.
4. **Settings → Rules → Rulesets → New branch ruleset:**
   - **`main`:**
     - restrict deletions;
     - block force pushes;
     - require a pull request (0 approvals; allowed merge methods: Merge);
     - require status check `test`. It appears in the picker after CI has run once.
   - **`beta`:**
     - restrict deletions;
     - block force pushes;
     - require status check `test`, so auto-merge waits for the tests.
     - Don't require PRs here: CI fast-forwards `beta` after each stable release. That push still passes the `test` rule, because the commit already passed `test` on `main`.
5. **Your GitHub account:** turn on two-factor authentication. The app is unsigned, so your account is what protects users from a malicious update.

## Commit messages decide the version

Commits (or squash-merged PR titles) use [Conventional Commits](https://www.conventionalcommits.org/):

| Commit message | Release |
|---|---|
| `fix: guard drop not detected on southpaw` | patch (1.4.0 → 1.4.1) |
| `feat: slip detection` | minor (1.4.0 → 1.5.0) |
| `feat!: new recording format`, or a `BREAKING CHANGE:` footer | major |
| `chore:`, `docs:`, `ci:`, `test:`, `refactor:` | no release |

If nothing release-worthy has been merged, nothing is published.

## Day to day

1. Work on a branch off `beta` and open a PR into `beta`.
2. Turn on auto-merge with a merge commit (`gh pr merge <n> --auto --merge`). GitHub merges it once the `test` check passes (DESIGN.md D33), and a beta release ships to Beta users.
3. When beta is good, open a PR **`beta` → `main`** and merge it with **Create a merge commit** (not squash). A stable release ships to everyone. Merging into `main` always needs the owner's go-ahead.
   - Promote by the 9th beta after the last stable. The app reads only the 10 newest releases, so from the 10th beta on, Beta users can't **Switch now** to Main until a new stable ships.
   - CI fetches the previous stable release by its tag to build the delta update, so the number of betas doesn't affect Main's update size.
4. CI then moves `beta` up to the new stable tag, so the next beta is numbered after it. Without this step, the next beta would be numbered lower than the stable and beta users would never receive it.

## Hotfix on stable

1. Branch off `main`, fix it with a `fix:` commit, and open a PR into `main`. `main` only allows merge commits, so the commit messages on the branch decide the version, not the PR title.
2. A stable patch ships.
3. CI can't fast-forward `beta` (it has newer commits), so it opens a `main` → `beta` PR. Merge it with a merge commit.

## Installing and updating

- **Installing:** users download `VRCBoxerCoach-stable-Setup.exe` from the latest release. Beta testers can use the beta Setup, or switch in Settings.
- **SmartScreen:** the app is unsigned, so Windows SmartScreen warns on first install. Click **More info → Run anyway**. Updates after that are downloaded by the app itself.
- **When the app looks for updates:** when it starts, every 4 hours, and when you click **Check now** on the Status tab. Not while recording.
- **When updates install:** at the next app start, or straight away if you click **Restart now** on the Status tab. Never during a session.
- **User data:** settings and recordings live in `%LocalAppData%\VRCBoxerCoach.Data\`, outside the install folder that updates replace.
- **`PACK_ID` (`VRCBoxerCoach`) must never change** after the first release. It's the install folder name.

## Dependency updates

Dependabot (`.github/dependabot.yml`) opens two grouped PRs a month, both into `beta`:

- NuGet packages, titled `fix(deps): …`. Merging it ships a beta.
- CI actions, titled `ci: …`. No release.

Dependabot alerts are on, so known vulnerabilities show up under **Security → Dependabot alerts**. Automatic security PRs are off, because they always target `main` and would skip beta.

## If something goes wrong

- **Bad stable release:** ship a fix (roll forward). Clients don't downgrade automatically.
- **Release job failed:** re-run the failed jobs. semantic-release won't duplicate a release whose tag already exists.
- **Publish job failed after the release was created:** re-run the failed jobs. It rebuilds from the same tag and merges into the existing release.
