# Marketing — working notes

One message everywhere (repo, website, posts, store listings):

> **Your Revit. Your AI. Your buttons.** Ask Claude Code, Codex or any MCP client for a Revit tool — and get a button
> on your ribbon. C# compiled live inside Revit, every version kept. Free, open source, Revit 2025–2027.

Audience: BIM coordinators and managers who already script (Dynamo, pyRevit) and hit their limits; Revit API developers;
AI-curious architects and engineers.

## Numbers

`pwsh build/Get-ReleaseStats.ps1` once a week (GitHub keeps traffic for 14 days only): downloads per release, stars,
views, referrers; one row per run in [`stats.csv`](stats.csv). Look at which referrer grows and feed that channel.

## Assets

| Asset | File | Where it goes |
| --- | --- | --- |
| Social preview 1280×640 | [`img/marketing/social-preview.png`](../../img/marketing/social-preview.png) (source: `social-preview.html`, render with Edge headless) | GitHub › Settings › General › Social preview; LinkedIn/Reddit link cards; website `og:image` |
| Hero GIF (AI → button) | `img/marketing/hero-ai-button.gif` — **to record**, see below | top of README, website hero, App Store |
| Pane GIF | [`img/Pane.gif`](../../img/Pane.gif) | top of README until the hero GIF exists |

Re-render the social preview after editing the HTML:

```powershell
& "${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe" --headless=new --hide-scrollbars --force-device-scale-factor=1 --window-size=1280,640 --screenshot="$PWD\img\marketing\social-preview.png" "file:///$PWD/img/marketing/social-preview.html"
```

## Hero GIF — storyboard (15–20 s)

The one thing nobody else shows: you type a sentence, Revit gets a working button.

1. **0–3 s** — Revit with a plan view (real-looking project, not empty), the AnalyseTool pane open on the right; a
   terminal with Claude Code on the left, a third of the screen.
2. **3–7 s** — typed prompt (speed it up): *"Make a button that lists every door on this level with an empty Fire
   Rating and lets me fill it."*
3. **7–12 s** — fast-forward the agent's work (2–3 tool calls visible: `CreateExtension`, compile, `RunCommand`); the new
   button appears in the pane and on the ribbon.
4. **12–17 s** — click the button: the page with the doors opens, pick three, fill "EI30", the values land in the
   properties.
5. **17–20 s** — end card: *Your Revit. Your AI. Your buttons.* + "Free · Revit 2025–2027".

Recording: ScreenToGif (free), 1280 px wide, 12–15 fps, under 8 MB for GitHub (else MP4 for the site and LinkedIn,
GIF only for README). Clean Revit UI: hide unrelated add-in tabs, English UI for the international version, a large
font in the terminal. Record the same take also as an MP4 with captions — it is the first LinkedIn/YouTube Shorts post.

## Website (analysetool-revit.netlify.app)

The hero message already matches. Open points (the site source is not in this repo):

- [ ] Hero: the MP4 of the hero GIF instead of a static picture, autoplay muted loop.
- [ ] `og:image` / `twitter:image` = the social preview, `og:title` / `og:description` = the message above.
- [ ] Privacy-friendly analytics without a cookie banner: GoatCounter (free) or Plausible; count clicks on
      "Download — free".
- [ ] "Download" links with `?utm_source=site` are not counted by GitHub — compare the site's download clicks with the
      release downloads in `stats.csv` instead.
- [ ] One line of social proof under the hero once there is some (users, a quote).

## Next steps (after the basics)

1. Autodesk App Store listing (free app).
2. MCP directories: official MCP Registry, Smithery, Glama, mcp.so; PR to `awesome-mcp-servers`.
3. Claude Code / Codex plugin marketplaces (the plugin ships in `source/AnalyseTool/Plugin`).
4. Weekly content: a 60–90 s video per "wow" + a LinkedIn post; tutorials (pyRevit/Dynamo script → button).
5. Communities: Revit API forum, r/Revit, r/bim, BIM groups on LinkedIn and Telegram, The Building Coder.
