# Let main ship Hordebreak to itch.io

Host Hordebreak on **itch.io**, not GitHub Pages. One GitHub Actions workflow handles a push to `main` in three jobs. It runs the 442 EditMode tests with GameCI's test runner. If they pass, it builds the web player through the existing `WebBuild.BuildFromCommandLine`. It then pushes the build with butler to an itch page that stays in **Draft** until 0.1's polish is done. itch wins on three counts. It keeps the page hidden while CI deploys to it. It serves the current gzip + decompression-fallback build with no settings change. It works whether the repo is public or private. GitHub Pages on a Free account needs a public repo and is always public, so it cannot give a private preview. Expect a **cold run of roughly 45-90 minutes** (inferred). Most runs will be cold: pushes to `main` are rare, and GitHub evicts caches unused for 7 days. On a public repo the pipeline costs nothing. On a private repo one cold run uses about $0.40-0.90 of the $12 monthly Actions allowance. The owner sets up four secrets by hand: three for the Unity Personal license and one butler API key. One risk must be closed before the page goes Public. itch serves each upload from a new URL path, and Unity's web PlayerPrefs, where `SaveService` keeps the save, is keyed on that path. So every deploy could wipe players' saves. Test it by deploying twice to the Draft page. If the save is lost, move it to a fixed storage key.

**How claims are marked.** **[measured]** means someone observed it directly: a curl request, a repo file, or a file count. **[documented]** means a vendor or tool doc states it, cited with a date. **[inferred]** means it is reasoning from those facts and has not been tested on this project.

## 1. Recommendation: itch.io, with the page in Draft until 0.1 ships

**Use itch.io as the host. Keep GitHub Pages as an optional mirror later.**

- **itch.io keeps the game private while CI deploys to it.** Draft is the default visibility. Only editors and people with the secret link can open the page. Visibility is a page setting, separate from builds, so going Public needs no re-upload ([itch.io: access control](https://itch.io/docs/creators/access-control), undated, fetched 2026-12-15) **[documented]**.
- **The current build works on itch as it is.** itch detects gzip by file content and sends `Content-Encoding: gzip` ([itch.io: Uploading HTML5 games](https://itch.io/docs/creators/html5), fetched 2026-12-15) **[documented]**. `WebBuild.cs` forces gzip with decompression fallback, so the browser decompresses natively and the fallback is a safety net **[inferred]**.
- **The page already has what the plan needs.** An itch page holds a description, screenshots, a video and an embedded player. The only extra work is the embed settings.
- **It works with any repo visibility.** butler pushes from any runner with an API key ([itch.io: butler login](https://itch.io/docs/butler/login.html), fetched 2026-12-15) **[documented]**.
- **GitHub Pages is weaker for this plan.** On GitHub Free, Pages needs a public repo. Every Pages site is publicly reachable, and private Pages needs GitHub Enterprise Cloud ([GitHub Docs: Creating a Pages site](https://docs.github.com/en/pages/getting-started-with-github-pages/creating-a-github-pages-site); [Changing Pages visibility](https://docs.github.com/en/pages/getting-started-with-github-pages/changing-the-visibility-of-your-github-pages-site), fetched 2026-12-15) **[documented]**. Its strong points are a fixed URL, which keeps saves across deploys, and a clean `<owner>.github.io/<repo>` portfolio link.

## 2. The pipeline: four stages, about 45-90 minutes cold

**Trigger.**
- The workflow runs on every push to `main`.
- It also runs on **manual dispatch** ("Run workflow"). A manual run can rehearse the pipeline on the `Version_0.1` branch. It deploys only if you tick a box.
- Pushes to `main` happen a few times a month at most, so the workflow rarely runs.
- A `concurrency` group cancels an older run when a newer one starts. Two runs never activate the Unity license at once.

**Job 1: test.**
1. Free disk space on the runner. Standard Linux runners have 14 GB of SSD ([GitHub Docs: hosted runners](https://docs.github.com/en/actions/reference/runners/github-hosted-runners), fetched 2026-12-15) **[documented]**.
2. Check out the repo without LFS, restore the `.git/lfs` cache, then `git lfs pull`. This is GameCI's recipe ([GameCI getting started](https://game.ci/docs/github/getting-started), fetched 2026-12-15) **[documented]**.
3. Restore the `Library` cache.
4. Run `game-ci/unity-test-runner` with `testMode: editmode`. It posts a check run with the results.
5. Upload the test results as an artifact, even on failure.

**Job 2: build.** It runs only if Job 1 passed (`needs: test`).
1. Repeat the disk cleanup and the LFS checkout. The LFS cache saved by Job 1 is restored here, so LFS downloads once per run.
2. Restore a separate `Library-WebGL` cache.
3. Run `game-ci/unity-builder` with `targetPlatform: WebGL` and `buildMethod: Hordebreak.EditorTools.WebBuild.BuildFromCommandLine`. The method writes `Builds/Web`. It calls `EditorApplication.Exit(1)` on failure, which turns the step red **[measured, repo code]**.
4. Check that `Builds/Web/index.html` exists, then upload `Builds/Web` as an artifact kept for 7 days.

**Job 3: deploy.** It runs only if Job 2 passed.
1. Download the build artifact.
2. Install butler at a pinned version.
3. Run `butler push` to `<user>/<game>:html5`.

The build goes live on the Draft page as soon as the upload finishes ([itch.io: Pushing builds](https://itch.io/docs/butler/pushing.html), fetched 2026-12-15) **[documented]**.

**Time estimate.** All times are **[inferred]**. Nobody has published measured GameCI times for a Unity 6 WebGL build on GitHub runners, and this pipeline has not run yet.

| Stage | Cold (no cache) | Warm (caches hit) |
|---|---|---|
| Runner setup, disk cleanup, checkout, LFS (146 MB) | 2-4 min | 2-3 min |
| Test job: pull Unity image, import project, run 442 tests | 15-30 min | 5-10 min |
| Build job: pull WebGL image, import, IL2CPP + Emscripten build | 25-50 min | 15-30 min |
| Deploy job: download artifact, butler push | 1-3 min | 1-3 min |
| **Total, public repo (4 vCPU, 16 GB RAM)** | **45-90 min** | **25-45 min** |

These ranges rest on the following evidence:
- One user reported a Unity 6 WebGL build of about 13 minutes, against 6-7 minutes in 2022 ([Unity Discussions](https://discussions.unity.com/t/unity-6-webgl-building-takes-a-lot-of-time/1543746), late 2024).
- Unity's tracker lists IL2CPP player builds as 25-50% slower in Unity 6 than in 2022.3 ([Unity issue tracker](https://issuetracker-mig.prd.it.unity3d.com/issues/building-the-player-takes-25-50-percent-more-time-in-unity-6-compared-to-2022-dot-3-when-the-il2cpp-scripting-backend-is-selected), undated).
- The local `Library` is 2.5 GB **[measured]**, so a cold import is not quick.

A **private** repo runs on 2 vCPU and 8 GB of RAM instead of 4 vCPU and 16 GB ([GitHub Docs: hosted runners](https://docs.github.com/en/actions/reference/runners/github-hosted-runners), fetched 2026-12-15) **[documented]**. Expect up to about twice the time there **[inferred]**.

**Plan for cold runs.** GitHub removes cache entries unused for 7 days ([GitHub Docs: dependency caching](https://docs.github.com/en/actions/reference/workflows-and-actions/dependency-caching), fetched 2026-12-15) **[documented]**. With a few pushes a month, most runs will find the caches gone **[inferred]**. Write down the times of the first real run and replace this table with them.

## 3. Secrets and setup steps the owner must do by hand

Do these in order. Steps 1-5 come before the first run. Steps 6-10 come after it.

1. **Answer the repo-visibility question** (section 8). It decides costs, runner size and whether Pages is possible.
2. **Get a Unity Personal license file for CI.** GameCI's steps ([GameCI activation docs](https://game.ci/docs/github/activation), undated, fetched 2026-12-15) **[documented]**:
   - In Unity Hub, log in with the account CI will use.
   - Open Preferences > Licenses > Add and choose "Get a free personal license".
   - Copy `C:\ProgramData\Unity\Unity_lic.ulf`. The page warns that a license can show in Hub without this file being created. Check that the file exists.
   - GameCI then advises signing out of Hub, because signing out is how a Personal license is returned. Hub 3.7.0 and later have no Return button for Personal.
   - Unity's own manual says command-line activation does not apply to Personal; you activate by logging in to Hub ([Unity 6.3 manual: Managing your license](https://docs.unity.com/en-us/engine/6000.3/manual/get-started/install-and-upgrade/licenses-and-activation/managing-your-unity-license), fetched 2026-12-15) **[documented]**.
3. **Add three repository secrets.** Go to GitHub > Settings > Secrets and variables > Actions. Add:
   - `UNITY_LICENSE`: the whole contents of the `.ulf` file.
   - `UNITY_EMAIL`: the Unity account email.
   - `UNITY_PASSWORD`: the Unity account password.

   The test runner has required email and password since v4.1.0 ([unity-test-runner releases](https://api.github.com/repos/game-ci/unity-test-runner/releases?per_page=10), 2023-12-13) **[documented]**.
4. **Create the itch page and the butler key.**
   - On itch, create a new project. Set Kind of project to **HTML**. Leave Visibility on **Draft**.
   - Do not upload a zip by hand. A leftover manual upload can keep serving instead of the butler build ([itch.io forum](https://itch.io/t/2340930/butler-uploads-html5-but-browser-doesnt-see-new-version), 2022-2023) **[documented, possibly stale]**.
   - Install butler locally and run `butler login` once.
   - Copy the API key whose source is `wharf` from the itch API keys page ([itch.io: butler login](https://itch.io/docs/butler/login.html)). Add it as the repository secret `BUTLER_API_KEY`.
   - The key covers the whole account. If it ever appears in a log, revoke it **[documented]**.
   - Add the repository **variable** (not a secret) `ITCH_GAME` with the page as `itch-user/game-slug`. The workflow stops with a clear error if it or the key is missing.
5. **The workflow file exists:** `.github/workflows/web.yml` (2026-12-16), built from section 4 with four changes: the itch page comes from the `ITCH_GAME` variable, a newer push waits instead of cancelling a running deploy, the disk-cleanup action is pinned to v1.3.1, and the Pages job is left out. It must reach `main` to run. The Run workflow button appears only once the file is on `main`. That is standard GitHub behaviour, not checked in this research **[inferred]**.
6. **Run it once.** Use a manual run with deploy ticked, or a push to `main`.
7. **Set up the itch embed** on Edit game, after the first push. Channel names do not mark an upload as HTML5 ([itch.io: Pushing builds](https://itch.io/docs/butler/pushing.html); [Uploading HTML5 games](https://itch.io/docs/creators/html5)) **[documented]**.
   - Tick "This file will be played in the browser" on the `html5` upload.
   - Choose "Embed in page" with a viewport of 960×600 or 1280×720.
   - Turn on the fullscreen button.
   - Keep "Click to play" on. Auto-start can mute audio.
   - Leave "Mobile friendly" unticked: there is no touch input. On a touch-only device the page shows a "needs a keyboard or a gamepad" notice with a Load anyway button instead of loading (owner decision 2026-12-16).
   - Never rename the `html5` channel. A new channel needs the checkbox again **[inferred]**.
8. **Check the Draft page.**
   - Open the secret URL in a private window. Draft HTML5 games playing through the secret link rests on a 2024 forum post ([intfiction.org](https://intfiction.org/t/itch-io-can-be-used-to-host-games-privately-during-testing-draft-mode/72772), ~2024) **[documented, community]**.
   - In DevTools > Network, confirm `Web.data.unityweb` and `Web.wasm.unityweb` arrive with `content-encoding: gzip`.
9. **Run the save test** (section 7, risk 1). It needs a second deploy.
10. **Fill the page:** description, controls, screenshots, the Break the horde clip and the note on how the game was made. When 0.1's polish is done, set Visibility to **Public**.

**If you choose GitHub Pages instead:**
- Make the repo public.
- Go to Settings > Pages > Build and deployment > Source and choose **GitHub Actions** ([GitHub Docs: publishing source](https://docs.github.com/en/pages/getting-started-with-github-pages/configuring-a-publishing-source-for-your-github-pages-site)) **[documented]**.
- Optionally, add yourself as a required reviewer on the `github-pages` environment, with "Prevent self-review" off. That gives a click-to-approve pause before each deploy. Required reviewers exist only on public repos on Free ([GitHub Docs: deployments and environments](https://docs.github.com/en/actions/reference/workflows-and-actions/deployments-and-environments), fetched 2026-12-15) **[documented]**.
- No butler key is needed.

## 4. A draft workflow, pinned to the last pre-CLI GameCI releases

This is a draft for review. It has not been created in the repo and has not been run. Replace `<user>/<game>` with the itch account and game slug.

Version choices:
- **Unity 6.6 needs 1 GiB of shared memory.** Builds without it fail with "Insufficient shared memory available". Only GameCI releases from September 2026 onward pass `--shm-size=1025m`: unity-builder v4.8.2 / v5.0.1 / v6.x, and unity-test-runner v4.3.2 / v4.4.x ([unity-builder v5.0.1](https://github.com/game-ci/unity-builder/releases/tag/v5.0.1), 2026-09-01; [unity-test-runner releases](https://api.github.com/repos/game-ci/unity-test-runner/releases?per_page=10)) **[documented]**.
- **The draft pins v4.8.2 and v4.3.2.** Both are the last releases before GameCI rewrote the actions around its CLI. The rewrites (v6.0.x, v4.4.x) have already needed image-selection fixes **[inferred]**.
- **Docker images exist for 6000.6.6f1.** The WebGL images were published on 2026-10-15 (`-3`) and 2026-11-17 (`-4`) ([Docker Hub tags](https://hub.docker.com/v2/repositories/unityci/editor/tags?page_size=50&name=6000.6.6f1-webgl)) **[documented]**.

```yaml
# .github/workflows/web.yml  (DRAFT, not created yet)
name: Test, build and deploy web

on:
  push:
    branches: [main]
  workflow_dispatch:            # "Run workflow" button, e.g. to rehearse on Version_0.1
    inputs:
      deploy:
        description: "Also push the build to the itch.io Draft page"
        type: boolean
        default: false

concurrency:                    # never two runs (two Unity activations) at once
  group: web-${{ github.ref }}
  cancel-in-progress: true

permissions:
  contents: read

jobs:
  test:
    name: EditMode tests
    runs-on: ubuntu-latest
    timeout-minutes: 90
    permissions:
      contents: read
      checks: write             # lets the test runner post a "Test results" check
    env:
      UNITY_LICENSE: ${{ secrets.UNITY_LICENSE }}
      UNITY_EMAIL: ${{ secrets.UNITY_EMAIL }}
      UNITY_PASSWORD: ${{ secrets.UNITY_PASSWORD }}
    steps:
      - name: Free disk space (runner has 14 GB)
        uses: jlumbroso/free-disk-space@main   # pin to a commit SHA before use
        with:
          large-packages: false   # the slow part; the rest frees enough
          tool-cache: false

      - name: Checkout (no LFS yet)
        uses: actions/checkout@v4
        with:
          lfs: false

      - name: List LFS objects
        run: git lfs ls-files -l | cut -d' ' -f1 | sort > .lfs-assets-id

      - name: Restore LFS cache
        uses: actions/cache@v4
        with:
          path: .git/lfs
          key: lfs-${{ hashFiles('.lfs-assets-id') }}
          restore-keys: lfs-

      - name: Pull LFS files (only missing ones download)
        run: |
          git lfs pull
          git add .
          git reset --hard        # also removes .lfs-assets-id again

      - name: Restore Library cache (EditMode)
        uses: actions/cache@v4
        with:
          path: Library
          key: Library-EditMode-${{ hashFiles('Assets/**', 'Packages/**', 'ProjectSettings/**') }}
          restore-keys: Library-EditMode-

      - name: Run EditMode tests
        id: tests
        uses: game-ci/unity-test-runner@v4.3.2   # has the Unity 6.6 shared-memory fix
        with:
          testMode: editmode
          githubToken: ${{ secrets.GITHUB_TOKEN }}
          checkName: EditMode test results

      - name: Upload test results
        if: always()
        uses: actions/upload-artifact@v4
        with:
          name: test-results
          path: ${{ steps.tests.outputs.artifactsPath }}
          retention-days: 7

  build:
    name: Web build
    needs: test
    runs-on: ubuntu-latest
    timeout-minutes: 150
    env:
      UNITY_LICENSE: ${{ secrets.UNITY_LICENSE }}
      UNITY_EMAIL: ${{ secrets.UNITY_EMAIL }}
      UNITY_PASSWORD: ${{ secrets.UNITY_PASSWORD }}
    steps:
      - uses: jlumbroso/free-disk-space@main     # pin to a commit SHA before use
        with:
          large-packages: false
          tool-cache: false

      - uses: actions/checkout@v4
        with:
          lfs: false

      - run: git lfs ls-files -l | cut -d' ' -f1 | sort > .lfs-assets-id

      - uses: actions/cache@v4                    # restores what the test job saved
        with:
          path: .git/lfs
          key: lfs-${{ hashFiles('.lfs-assets-id') }}
          restore-keys: lfs-

      - run: |
          git lfs pull
          git add .
          git reset --hard

      - name: Restore Library cache (WebGL)
        uses: actions/cache@v4
        with:
          path: Library
          key: Library-WebGL-${{ hashFiles('Assets/**', 'Packages/**', 'ProjectSettings/**') }}
          restore-keys: Library-WebGL-

      - name: Build web player
        uses: game-ci/unity-builder@v4.8.2        # has the Unity 6.6 shared-memory fix
        with:
          targetPlatform: WebGL
          buildMethod: Hordebreak.EditorTools.WebBuild.BuildFromCommandLine
          versioning: None          # no git-history version; WebBuild.cs sets the version
          allowDirtyBuild: true     # import rewrites some assets (e.g. the font asset)

      - name: Check the build exists
        run: |
          test -f Builds/Web/index.html
          du -sh Builds/Web
          ls -la Builds/Web/Build

      - name: Upload web build
        uses: actions/upload-artifact@v4
        with:
          name: web-build
          path: Builds/Web
          retention-days: 7         # keeps the 500 MB Free artifact pool clear

  deploy-itch:
    name: Deploy to itch.io
    needs: build
    if: github.event_name == 'push' || inputs.deploy
    runs-on: ubuntu-latest
    timeout-minutes: 15
    steps:
      - uses: actions/download-artifact@v4
        with:
          name: web-build
          path: web

      - uses: remarkablegames/setup-butler@v3
        with:
          butler-version: 15.32.0   # pinned; LATEST was 15.32.0 on 2026-12-15

      - name: Push to itch.io
        env:
          BUTLER_API_KEY: ${{ secrets.BUTLER_API_KEY }}
        run: >
          butler push web <user>/<game>:html5
          --userversion "0.1.${{ github.run_number }}"
          --if-changed

  # --- Alternative: GitHub Pages instead of itch (public repo only on GitHub Free) ---
  # deploy-pages:
  #   needs: build
  #   if: github.event_name == 'push' || inputs.deploy
  #   runs-on: ubuntu-latest
  #   permissions:
  #     pages: write
  #     id-token: write
  #   environment:
  #     name: github-pages
  #     url: ${{ steps.deployment.outputs.page_url }}
  #   steps:
  #     - uses: actions/download-artifact@v4
  #       with: { name: web-build, path: web }
  #     - uses: actions/configure-pages@v6
  #     - uses: actions/upload-pages-artifact@v5
  #       with: { path: web }
  #     - id: deployment
  #       uses: actions/deploy-pages@v5
```

How each choice traces to its source:
- **Test runner inputs.** `testMode`, `githubToken`, `checkName` and the `artifactsPath` output come from the [GameCI test-runner docs](https://game.ci/docs/github/test-runner) **[documented]**.
- **Builder inputs.** `buildMethod`, `targetPlatform`, `versioning` and `allowDirtyBuild` come from the [GameCI builder docs](https://game.ci/docs/github/builder) **[documented]**.
- **butler.** The install action and the push flags (`--userversion`, `--if-changed`) come from [remarkablegames/setup-butler](https://github.com/remarkablegames/setup-butler) (v3.0.4, 2026-10-26) and [itch.io: Pushing builds](https://itch.io/docs/butler/pushing.html) **[documented]**.
- **Pinned butler version.** The broth `LATEST` URL returned `15.32.0` on 2026-12-15 **[measured]**.
- **Pages actions.** The major versions and permissions come from the [deploy-pages README](https://github.com/actions/deploy-pages) and [GitHub Docs: custom Pages workflows](https://docs.github.com/en/pages/getting-started-with-github-pages/using-custom-workflows-with-github-pages) **[documented]**.

Unverified points:
- **Build output path.** Whether the builder container leaves `Builds/Web` in the workspace was not checked. GameCI's default output is `build/`, but the custom method writes its own path **[inferred]**. The "Check the build exists" step catches this on the first run.
- **Action versions.** `actions/checkout`, `actions/cache`, `upload-artifact` and `download-artifact` are shown at v4, which still works. Newer majors may exist: upload-pages-artifact v5 already uses upload-artifact v7. Check before committing.

## 5. Build settings to change in Unity: none for itch, two for Pages

**For itch.io, no compression change is needed.** itch sniffs gzip and sets `Content-Encoding: gzip`. It sets `br` only for files ending in `.br` ([itch.io: Uploading HTML5 games](https://itch.io/docs/creators/html5)) **[documented]**. With fallback on, Unity names the files `.unityweb` and embeds a JS decompressor for the case where the browser did not decompress ([Unity 6.6 manual: Deploy a Web application](https://docs.unity.com/en-us/engine/6000.6/manual/platform-specific/webgl/building-distribution/deploying), fetched 2026-12-15) **[documented]**. On itch the browser should decompress natively, and the fallback stays as a safety net **[inferred]**. Verify it in step 8. Brotli without fallback is smaller to download, but it is an optional experiment, not a 0.1 task.

**Fix this in either case: the stale version.** `WebBuild.ApplySettings()` writes `Version = "0.0.5"` into `PlayerSettings.bundleVersion` on every build **[measured, repo code]**. A 0.1 build would report itself as 0.0.5. Change the constant to `0.1.0` before the release build.

**For GitHub Pages, change two settings, in `WebBuild.cs`.** `ApplySettings()` forces the web settings on every build **[measured, repo code]**, so changing Player Settings alone would be overwritten.
- **Set `compressionFormat` to `Disabled` and `decompressionFallback` to `false`.** Pages sends no custom headers. It does gzip `.wasm`, `.data` and `.js` on the fly with the right `Content-Type`. On 2026-12-15, a Unity build on Pages served its wasm as `application/wasm` with gzip, shrinking 46.7 MB to 12.0 MB on the wire, and served no Brotli ([measured build](https://andersongacfilho.github.io/webgl-builds/solar-system/Build/)) **[measured]**. This setup gives native decompression and WebAssembly streaming. Unity says the fallback turns streaming off ([Unity 6.6 manual](https://docs.unity.com/en-us/engine/6000.6/manual/platform-specific/webgl/building-distribution/deploying)) **[documented]**.
- **Consider `nameFilesAsHashes = true`.** Pages caches every file for 10 minutes (`max-age=600`) **[measured]**. With fixed file names, a player who loads soon after a deploy could get an old loader with new data. Hashed names prevent that mix **[inferred]**.

**No CI-only Unity settings are needed.** The page template, data caching and exception settings all come from `ApplySettings()`, so the CI build matches a local menu build **[inferred]**.

## 6. Costs and quotas: free on a public repo, small on a private one

The whole plan fits inside free quotas. The one quota to watch is LFS bandwidth.

| Item | Quota on GitHub Free | Use per cold run | Verdict |
|---|---|---|---|
| Actions minutes, public repo | Standard runners free and unmetered **[documented]** | 0 | Free |
| Actions minutes, private repo | $12/month pool; Linux 2-core $0.006/min, about 2,000 min **[documented]** | About 70-150 billable min, $0.40-0.90 **[inferred]** | Roughly 13-30 cold runs a month; a few are needed |
| Git LFS bandwidth | 10 GiB/month; Actions downloads count against it **[documented]** | About 146 MB, once per run thanks to the LFS cache **[measured size]** | About 70 runs a month, shared with your own pulls |
| Git LFS storage | 10 GiB **[documented]** | 148 MB in `.git/lfs` **[measured]** | About 1.5% used |
| Actions cache | 10 GB per repo; entries unused for 7 days are evicted **[documented]** | LFS cache plus two `Library` caches (local `Library` is 2.5 GB **[measured]**) | Fits; often evicted between rare pushes |
| Artifact storage | 500 MB, shared with Packages **[documented]** | Build artifact about 35-60 MB **[inferred]**, kept 7 days | Fine with `retention-days: 7` |
| itch.io HTML5 | 500 MB extracted, 1,000 files, 200 MB per file **[documented]** | Last build 31 MB **[measured, 2026-12-11]**, next one larger | Far inside |
| GitHub Pages (if used) | 1 GB site, 100 GB/month soft bandwidth, 10-min deploy timeout **[documented]** | About 40 MB per first visit **[inferred]** | About 2,500 cold loads a month |

Sources for the table:
- Actions compute, storage and cache: [GitHub Docs: Actions billing](https://docs.github.com/en/billing/concepts/product-billing/github-actions), fetched 2026-12-15. The $12 dollar-based pool replaced the minute count on 2026-10-28 ([GitHub Changelog](https://blog.github.com/changelog/2026-10-28-work-from-anywhere-with-a-new-connected-copilot-cloud-experience/)).
- LFS: [GitHub Docs: Git LFS billing](https://docs.github.com/en/billing/concepts/product-billing/git-lfs), fetched 2026-12-15. Data packs are gone.
- itch: [itch.io: Uploading HTML5 games](https://itch.io/docs/creators/html5).
- Pages: [GitHub Docs: Pages limits](https://docs.github.com/en/pages/getting-started-with-github-pages/github-pages-limits).

**What happens over quota.**
- **LFS.** On a $0 budget, LFS is blocked until the 1st of the next month instead of being billed. That blocks your local pulls as well as CI ([GitHub Docs: Git LFS billing](https://docs.github.com/en/billing/concepts/product-billing/git-lfs)) **[documented]**.
- **Actions.** Without a payment method, Actions stops when the pool is used up ([GitHub Docs: Actions billing](https://docs.github.com/en/billing/concepts/product-billing/github-actions)) **[documented]**.

Neither is likely at a few pushes a month.

**What is never free.** Larger runners are billed even on public repos ($0.012/min for 4-core). Do not use them ([GitHub Docs: runner pricing](https://docs.github.com/en/billing/reference/actions-runner-pricing)) **[documented]**.

## 7. Risks, and how the game stays private until 0.1 is done

**Keeping the game private.** Two layers do this.
- **The trigger.** The workflow deploys only on a push to `main`, or on a manual run with "deploy" ticked. `main` receives 0.1 only when the version is merged.
- **The itch page.** It stays in Draft until you flip it to Public. Draft shows the game only to editors and holders of the secret link. Restricted with a password is the stricter option if the secret link spreads ([itch.io: access control](https://itch.io/docs/creators/access-control)) **[documented]**.
- **GitHub Pages has no such layer.** Any deploy is public at once ([GitHub Docs: Creating a Pages site](https://docs.github.com/en/pages/getting-started-with-github-pages/creating-a-github-pages-site)) **[documented]**. The only gate is not deploying, through manual dispatch or a required-reviewer environment.
- **A public repo exposes the source and LFS assets.** That is true whichever host you pick. It is a separate decision from the game page (section 8).

| # | Risk | Evidence | Mitigation |
|---|---|---|---|
| 1 | **Each itch deploy resets players' saves.** `SaveService` keeps the save JSON and its backup in PlayerPrefs (key `hordebreak_save`) in the web build **[measured, repo code]**. An itch admin wrote that "the path of the game is unique per upload and build", so Unity's path-based storage moves with every deploy ([itch.io forum](https://itch.io/t/1981802/losing-playerprefs-between-uploads), Mar 2022) | **[documented, 2022, staff]**; not checked on Unity 6.6 | **Test:** on the Draft page, play, save, deploy again, reload, check the save. **Fix if it fails:** store the save under a fixed key. Use a small `.jslib` that calls `localStorage`, or a fixed `/idbfs/<game>-<suffix>` path with an explicit file-system sync ([ddmeow devlog](https://ddmeow.itch.io/psycho-bathroom/devlog/270828/how-to-make-your-save-persistent-through-different-builds-at-itchio-unitys-webgl), Jun 2021; [itch.io blog](https://itch.io/blog/692964/saving-game-data-for-web-based-games-hosted-in-itchio-and-built-in-unity), ~2024). Add a unique suffix: all itch games share one storage origin **[inferred]**. Close this before going Public. |
| 2 | **Unity Personal activation fails in CI.** Nobody documents how long a Hub-made `.ulf` lasts, how many seats Personal allows, or whether 2FA breaks email-and-password activation | **[documented gap]** in [GameCI](https://game.ci/docs/github/activation) and the [Unity manual](https://docs.unity.com/en-us/engine/6000.3/manual/get-started/install-and-upgrade/licenses-and-activation/managing-your-unity-license) | Make a fresh `.ulf` and update the secret. If activation keeps failing, run a self-hosted runner on the dev PC, which is free on GitHub ([GitHub Docs: Actions billing](https://docs.github.com/en/billing/concepts/product-billing/github-actions)). Use it only with a private repo, because a fork's pull request could run code on the PC **[inferred]**. |
| 3 | **Unity 6.6 needs 1 GiB of shared memory.** Older GameCI versions fail | **[documented]** ([unity-builder v5.0.1](https://github.com/game-ci/unity-builder/releases/tag/v5.0.1)) | Use the pinned versions in the YAML or newer. |
| 4 | **The runner runs out of disk or memory.** It has 14 GB of SSD; a private repo gets only 8 GB of RAM for the Emscripten link | **[documented]** specs, **[inferred]** effect | Free disk space first. On a private repo, watch the first run. If the link runs out of memory, use a self-hosted runner. |
| 5 | **itch shows an old build.** A zipped push or a manual upload left on the page has kept serving old builds | **[documented, 2023, possibly stale]** ([itch.io forum](https://itch.io/t/3088103/html5-games-not-updating-on-site-after-butler-push)) | Push the unzipped folder, as the YAML does. Never upload by hand to the same page. |
| 6 | **The butler key leaks.** It covers the whole itch account | **[documented]** ([itch.io: butler login](https://itch.io/docs/butler/login.html)) | Keep it only in a secret, never echo it, and revoke it from the API keys page if it leaks. |
| 7 | **The GameCI rewrite changes behaviour.** v6.0.x and v4.4.x wrap the new CLI and have already needed fixes | **[documented]** ([unity-builder releases](https://api.github.com/repos/game-ci/unity-builder/releases?per_page=12)) | Pin exact versions. Upgrade only on purpose. |
| 8 | **Build size grows past expectations.** 29 MB of music WAVs were added after the last 31 MB build | **[measured]** input, **[inferred]** effect | Check `du -sh` in the build log. Vorbis import settings decide the real size. itch's 500 MB limit is far away. |

## 8. Open questions for the owner

1. **Is the repo public or private?** This table shows what changes.

| | Public repo | Private repo (GitHub Free) |
|---|---|---|
| Actions minutes on standard runners | Free | $12/month pool **[documented]** |
| Runner size | 4 vCPU, 16 GB RAM | 2 vCPU, 8 GB RAM, so slower builds **[documented]** |
| Environments: required reviewers, wait timers, environment secrets | Yes | No **[documented]** |
| Branch protection and rulesets (tests must pass before merge) | Yes | No; `needs: test` still stops a red build from deploying **[documented]** |
| GitHub Pages | Yes | No; Pages needs a public repo on Free **[documented]** |
| Artifact retention | Up to 90 days | Up to 400 days **[documented]** |
| Self-hosted runner on your PC | Unsafe | Fine **[inferred]** |
| Source code and LFS assets | Visible to everyone | Visible only to you |

   Sources: [GitHub Docs: Actions billing](https://docs.github.com/en/billing/concepts/product-billing/github-actions); [deployments and environments](https://docs.github.com/en/actions/reference/workflows-and-actions/deployments-and-environments); [rulesets](https://docs.github.com/en/repositories/configuring-branches-and-merges-in-your-repository/managing-rulesets/available-rules-for-rulesets); [Pages](https://docs.github.com/en/pages/getting-started-with-github-pages/creating-a-github-pages-site); [artifact retention](https://docs.github.com/en/organizations/managing-organization-settings/configuring-the-retention-period-for-github-actions-artifacts-and-logs-in-your-organization). All fetched 2026-12-15.

2. **Confirm itch.io as the host.** Do you also want a GitHub Pages mirror for the portfolio link? A mirror needs a public repo, or a separate public repo that holds only the build, plus the two `WebBuild.cs` changes in section 5.
3. **May the workflow file go onto `main` before 0.1 is merged?** That enables the Run workflow button for a rehearsal from `Version_0.1`. Otherwise the first run happens at the 0.1 merge.
4. **Should tests also run on pushes to `Version_X` branches?** That catches failures earlier. It costs minutes on a private repo and about 146 MB of LFS bandwidth per cold run.
5. **Which Unity account does CI use, and does it have 2FA?** Nobody has confirmed that 2FA works with email-and-password activation.
6. **If the save test fails, which fix do you want?** The choices are a `localStorage` `.jslib` or a fixed `/idbfs` path. Is losing saves from earlier Draft builds acceptable? Only you play those.
7. **What version label should itch show?** The draft uses `0.1.<run number>`.
8. **Do you want to try Brotli without fallback on itch, after 0.1?** It gives a smaller download. It is not needed for launch.

## 9. Sources

All web pages were fetched on 2026-12-15 unless another date is given. "Undated" means the page shows no date.

**GameCI**
- [GameCI: builder docs](https://game.ci/docs/github/builder), undated (©2026)
- [GameCI: test-runner docs](https://game.ci/docs/github/test-runner), undated
- [GameCI: activation docs](https://game.ci/docs/github/activation), undated
- [GameCI: getting started (LFS and Library caching)](https://game.ci/docs/github/getting-started), undated
- [unity-builder v5.0.1 release (shared-memory fix)](https://github.com/game-ci/unity-builder/releases/tag/v5.0.1), 2026-09-01
- [unity-builder releases API](https://api.github.com/repos/game-ci/unity-builder/releases?per_page=12), releases through v6.0.1 (2026-12-11)
- [unity-test-runner releases API](https://api.github.com/repos/game-ci/unity-test-runner/releases?per_page=10), releases through v4.4.1 (2026-12-11)
- [Docker Hub: unityci/editor 6000.6.6f1-webgl tags](https://hub.docker.com/v2/repositories/unityci/editor/tags?page_size=50&name=6000.6.6f1-webgl), published 2026-10-15 and 2026-11-17

**Unity**
- [Unity 6.6 manual: Deploy a Web application](https://docs.unity.com/en-us/engine/6000.6/manual/platform-specific/webgl/building-distribution/deploying), undated
- [Unity 6.6 manual: Web Player settings](https://docs.unity.com/en-us/engine/6000.6/manual/platform-specific/webgl/develop/class-player-settings-web-gl), undated
- [Unity 6.3 manual: Managing your Unity license](https://docs.unity.com/en-us/engine/6000.3/manual/get-started/install-and-upgrade/licenses-and-activation/managing-your-unity-license), undated
- [Unity Discussions: Unity 6 WebGL building takes a lot of time](https://discussions.unity.com/t/unity-6-webgl-building-takes-a-lot-of-time/1543746), late 2024
- [Unity issue tracker: IL2CPP player build 25-50% slower in Unity 6](https://issuetracker-mig.prd.it.unity3d.com/issues/building-the-player-takes-25-50-percent-more-time-in-unity-6-compared-to-2022-dot-3-when-the-il2cpp-scripting-backend-is-selected), undated

**GitHub**
- [GitHub Docs: Actions billing](https://docs.github.com/en/billing/concepts/product-billing/github-actions), undated
- [GitHub Docs: runner pricing](https://docs.github.com/en/billing/reference/actions-runner-pricing), undated
- [GitHub Docs: GitHub-hosted runners](https://docs.github.com/en/actions/reference/runners/github-hosted-runners), undated
- [GitHub Docs: dependency caching](https://docs.github.com/en/actions/reference/workflows-and-actions/dependency-caching), undated
- [GitHub Docs: Actions limits](https://docs.github.com/en/actions/reference/limits), undated
- [GitHub Docs: Git LFS billing](https://docs.github.com/en/billing/concepts/product-billing/git-lfs), undated
- [GitHub Docs: deployments and environments](https://docs.github.com/en/actions/reference/workflows-and-actions/deployments-and-environments), undated
- [GitHub Docs: available rules for rulesets](https://docs.github.com/en/repositories/configuring-branches-and-merges-in-your-repository/managing-rulesets/available-rules-for-rulesets), undated, read through a search snippet
- [GitHub Docs: artifact and log retention](https://docs.github.com/en/organizations/managing-organization-settings/configuring-the-retention-period-for-github-actions-artifacts-and-logs-in-your-organization), undated
- [GitHub Changelog: dollar-based Actions compute pool](https://blog.github.com/changelog/2026-10-28-work-from-anywhere-with-a-new-connected-copilot-cloud-experience/), 2026-10-28
- [GitHub Docs: Creating a GitHub Pages site](https://docs.github.com/en/pages/getting-started-with-github-pages/creating-a-github-pages-site), undated
- [GitHub Docs: Changing the visibility of a Pages site](https://docs.github.com/en/pages/getting-started-with-github-pages/changing-the-visibility-of-your-github-pages-site), undated
- [GitHub Docs: Pages limits](https://docs.github.com/en/pages/getting-started-with-github-pages/github-pages-limits), undated
- [GitHub Docs: custom Pages workflows](https://docs.github.com/en/pages/getting-started-with-github-pages/using-custom-workflows-with-github-pages), undated
- [GitHub Docs: Pages publishing source](https://docs.github.com/en/pages/getting-started-with-github-pages/configuring-a-publishing-source-for-your-github-pages-site), undated
- [actions/deploy-pages README and releases](https://github.com/actions/deploy-pages), v5.0.1 (Sep 2026, year inferred)

**itch.io**
- [itch.io: Installing butler](https://itch.io/docs/butler/installing.html), undated
- [itch.io: butler login](https://itch.io/docs/butler/login.html), undated
- [itch.io: Pushing builds](https://itch.io/docs/butler/pushing.html), undated
- [itch.io: Uploading HTML5 games](https://itch.io/docs/creators/html5), undated
- [itch.io: Controlling who can access your project](https://itch.io/docs/creators/access-control), undated
- [remarkablegames/setup-butler](https://github.com/remarkablegames/setup-butler), v3.0.4, 2026-10-26
- [itch.io forum: Losing PlayerPrefs between uploads](https://itch.io/t/1981802/losing-playerprefs-between-uploads), Mar 2022, staff reply
- [ddmeow devlog: persistent saves across itch builds](https://ddmeow.itch.io/psycho-bathroom/devlog/270828/how-to-make-your-save-persistent-through-different-builds-at-itchio-unitys-webgl), Jun 2021
- [itch.io blog: saving game data for Unity web games on itch](https://itch.io/blog/692964/saving-game-data-for-web-based-games-hosted-in-itchio-and-built-in-unity), ~2024
- [itch.io forum: HTML5 not updating after butler push](https://itch.io/t/3088103/html5-games-not-updating-on-site-after-butler-push), Aug 2023
- [itch.io forum: butler upload not seen in browser](https://itch.io/t/2340930/butler-uploads-html5-but-browser-doesnt-see-new-version), 2022-2023
- [intfiction.org: itch.io Draft mode for private testing](https://intfiction.org/t/itch-io-can-be-used-to-host-games-privately-during-testing-draft-mode/72772), ~2024

**Measurements**
- curl of a Unity build on GitHub Pages, [andersongacfilho.github.io/webgl-builds](https://andersongacfilho.github.io/webgl-builds/solar-system/Build/): headers, gzip and `max-age=600`, 2026-12-15
- broth `LATEST` for butler on linux-amd64 returned `15.32.0`, 2026-12-15
- Repo facts gathered from the project: 682 LFS files and about 146 MB per checkout; `.git/lfs` 148 MB; local `Library` 2.5 GB; last web build 31 MB on 2026-12-11; `WebBuild.cs` and `SaveService.cs` read on 2026-12-15
