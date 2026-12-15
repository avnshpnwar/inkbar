# Inkbar: Frontend Plan

Status: **agreed design; all milestones, F0 to F6, are done** (see
[requirements-status.md](requirements-status.md)). Last updated 2026-12-15.

The tables show where each item stands: 🟢 done, 🟡 in progress or not measured
yet, 🔴 not started or missed its target.

This document covers *what* we build in `frontend/` and *why*. The rules for
talking to the server are in [architecture.md, section 7](architecture.md#7-collaboration-protocol)
and are not repeated here.

- [1. Goal](#1-goal)
- [2. The screens](#2-the-screens)
- [3. Functional requirements](#3-functional-requirements)
- [4. Non-functional requirements](#4-non-functional-requirements)
- [5. Decisions](#5-decisions)
- [6. Structure](#6-structure)
- [7. How live drawing works](#7-how-live-drawing-works)
- [8. Server additions](#8-server-additions)
- [9. Milestones](#9-milestones)
- [10. Risks](#10-risks)

---

## 1. Goal

**Someone gets a link in chat, opens it, types their name, and is drawing with
the team within 10 seconds. No account, no help needed.**

When two goals conflict, the higher one wins:

1. **Never lose a drawing.** Not on bad Wi-Fi, not on a server restart.
2. **The canvas comes first.** The board page is Excalidraw as it is, using the
   whole window. We add two small icons (present, save) and a few items in
   Excalidraw's own menu, and nothing else. Managing a board happens in that menu.
3. **Work without internet.** The browser talks to our server and nobody else.
4. **Be easy to change.** Someone new can find the right file in a minute.

### Not in version 1

- Accounts, permissions, comments, chat, voice or video.
- Listing all boards, or a trash page for deleted ones (architecture.md, non-goals).
- Drawing on a board that was never opened online, or installing it as an app.
- Editing on phones. Phones are view only; tablets and computers can edit.
- A logo. The product is called **Inkbar**.

---

## 2. The screens

There are two pages. Everything else is a small dialog.

### Home (`/`)

```
+--------------------------------------------------------------+
|  Inkbar                                  ( search )  ( theme ) |
|                                                              |
|   Draw together,                    +---------------------+  |
|   in real time.                     |   animation:        |  |
|                                     |   a board is made,  |  |
|   Create a board, share the link,   |   the link is sent, |  |
|   and start. No account needed.     |   cursors join and  |  |
|                                     |   draw together     |  |
|   [ + Create board ] [ Recent ]     +---------------------+  |
|                                                              |
|   1 Create            2 Share            3 Draw together     |
+--------------------------------------------------------------+
```

- **One screen, no scrolling** on a computer (checked from 1024x700 to 1920x1080).
  More content replaces the view by sliding in, it never makes the page longer.
  Phones may scroll.
- **Recent boards** is such a view. The button appears once a board was opened in this
  browser. "Back" and the browser's back button slide back.
- **Animation.** A short loop that shows the three steps. It is drawn with SVG and
  CSS, so there is no video to load and it follows the light or dark theme. It
  stands still for people who turned animations off on their computer.
- **Search.** A round icon that opens into a field when clicked (or with `/`).
  Results appear while typing. Arrow keys and Enter work; Esc closes it.
- **Create board** opens a small dialog: the name, and a switch **Hide from
  search**, with the text "Only people with the link can find this board."
- **Then the same dialog shows the link**, with **Copy link** and **Open board**.
  This is where sharing happens. Inside a board, people can copy the address from
  the browser.
- **The `:` menu on a recent board** has copy link and remove from this list. The list
  belongs to this browser, so nothing on the home page changes a board for others.

### Board (`/board/<id>`)

```
+--------------------------------------------------------------+
| (menu)      Excalidraw's own toolbar              (A)(B)(C)   |
|                                                              |
|                                                              |
|                     Excalidraw's canvas                      |
|                                                              |
|                                                              |
| zoom  undo                          ( present ) ( save ) ( ? ) |
+--------------------------------------------------------------+
```

| Ours | Where | What it does |
|---|---|---|
| **Present** | Next to `?` | Opens a menu with two choices, below |
| **Save** | Next to `?` | Shows whether everything is saved. A click saves now |
| **Home** | Excalidraw's own menu | Goes back to the home page |
| **Rename board** | Excalidraw's own menu | Changes the name for everyone |
| **Hide from search** or **Show in search** | Excalidraw's own menu | Changes it for everyone. A hidden board is shown again here, so the link is always enough |
| **Copy board** | Excalidraw's own menu | Asks for a name and whether to hide the copy, like **Create board**, and then shows the link of the copy. People on this board are not told |
| **Snapshots** | Excalidraw's own menu | Lists the nightly copies. Restoring one opens it as a new board, and this board stays as it is |
| **Delete board** | Excalidraw's own menu, last | Asks to type the board's name, and says how many other people are on the board. Then it is gone for everyone |
| **Open** | Excalidraw's own menu, or Ctrl+O, or dropping a file on the board | Replaces the drawing with the one in the file, for everyone. Asks first, unless the board is empty, and says how many other people are on it. Undo brings the old drawing back. A photo is added as an image |

Snapshots are here and not on the home page, because only someone who sees the drawing
knows what is missing. The browser's back button returns to the first board.

**When a board is deleted**, everyone on it sees "This board was deleted" instead of the
drawing, and it leaves their recent boards. Someone who was offline sees it when they are
back. After that, the link shows "Board not found". There is no undo in the app; whoever
runs the server can bring the board back for 30 days (architecture.md, D18).

**On a phone**, the board can be moved and zoomed but not changed, and a note says so.
The menu still works, and the phone follows presentations. A phone is a touch screen
whose shorter side is under 600 pixels.

The browser tab shows the board's name, cut after about 30 characters.

`(A)(B)(C)` are the people on the board, shown by Excalidraw itself. A
click on one follows that person, until I move my view or they leave. While someone
follows me, a small eye with their number appears next to them, and its tooltip has
the names.

**The save icon** (Lucide `save`):

| State | Icon | Tooltip |
|---|---|---|
| Everything is in the database | Grey | "All changes saved" |
| Changes are waiting | Green, with a small dot | "Saving changes. Click to save now." |
| No connection | Amber, crossed out | "You're offline. Your changes will be saved when you reconnect." |

The shape changes too, so it also works for people who don't see colours well.

**The present menu:**

| Choice | What happens |
|---|---|
| **Bring everyone here** | Everyone's view moves to mine once. After that they are free |
| **Start presenting** | Everyone's view stays locked to mine until I stop. A bar at the top says "Anna is presenting" |

The presenter stops with one click. Anyone else can end it too, after confirming
twice: "End Anna's presentation?" and then "Are you sure? This ends it for everyone
on the board."

### Look

Built with MUI, with our own theme so that it doesn't look like a standard MUI
site. Colours, corners and the light and dark themes match Excalidraw, so both
pages feel like one product. Movement is short (about 200 ms) and always explains
something: where a field came from, or what just changed.

---

## 3. Functional requirements

| ID | Requirement | Server | Status |
|---|---|---|---|
| FE-1 | **Landing page** that explains create, share, draw together, with an animation | | 🟢 |
| FE-2 | **Create a board** with a name and the choice to hide it from search | FR1 | 🟢 |
| FE-3 | **Search as you type** from an icon that opens into a field. Hidden boards never appear | FR1b, **S1** | 🟢 |
| FE-4 | **Recent boards** in their own view: the last 20 opened in this browser, hidden ones included. They stay until the browser's data is cleared. A board the server no longer has is removed when it is opened. Removing one from the list does not delete it | | 🟢 |
| FE-5 | **Enter a name once.** It is remembered on this computer and can be changed on the home page | FR3 | 🟢 |
| FE-6 | **Open a board by link.** A wrong link, a full board and a busy server each get their own clear message and a way forward | FR2 | 🟢 |
| FE-7 | **Share from the home page**: right after creating a board, and from each board's menu. If the browser forbids copying, the link is shown selected | | 🟢 |
| FE-8 | **Draw together live.** My undo never undoes someone else's work | FR4 | 🟢 |
| FE-9 | **Save status and save now** in one icon | **S2** | 🟢 |
| FE-10 | **Reconnect by itself** after a network drop or server restart, and send what I drew meanwhile | FR4 | 🟢 |
| FE-11 | **Warn when leaving** while changes are not in the database yet, and save at once (section 7) | **S2** | 🟢 |
| FE-12 | **See others**: cursor with name, laser pointer, selection, idle state | FR5 | 🟢 |
| FE-13 | **Follow** someone's view, stop by moving my own, and see who follows me. It also stops when that person leaves | FR6 | 🟢 |
| FE-14 | **Bring everyone here**, once | FR7 | 🟢 |
| FE-15 | **Present**: lock everyone's view to mine until I stop. People who join later are included. It ends by itself when the presenter leaves, and anyone else can end it after confirming twice | **S3** | 🟢 |
| FE-16 | **Images**: paste, drop or pick one. Others see a placeholder, then the image. A failed upload says why | FR8 | 🟢 |
| FE-17 | **Rename** a board, and **hide or show** it in search at any time, from the menu on the board page. People on the board see both changes at once | FR1a | 🟢 |
| FE-17a | **Copy a board** into a new one with its own link, for example a hidden one for fewer people | FR1c | 🟢 |
| FE-17b | **Delete a board** for everyone, after typing its name. People on the board are told at once | FR1d | 🟢 |
| FE-18 | **Snapshots**, from the menu on the board page: list them and restore one into a new board, which then opens | FR11 | 🟢 |
| FE-19 | **Export and import** with Excalidraw's own menu. Opening a file asks before it replaces everyone's drawing | | 🟢 |
| FE-20 | **Light and dark theme**, following the computer until the user chooses | | 🟢 |
| FE-21 | **Phones are view only**, with a short note that says so | | 🟢 |

S1 to S3 are small additions to the server (section 8).

---

## 4. Non-functional requirements

Targets are for a normal office laptop on a LAN. They are goals until we measure
them. The milestone that checks each one is in the Checked column. A target
stays 🟡 until F6 has measured it.

| ID | Requirement | Target | Checked | Status |
|---|---|---|---|---|
| FN-1 | **No lost work** | Nothing drawn is lost after 60 s offline, or after a server restart, while the tab stays open | F2 | 🟢 |
| FN-2 | **Same picture for everyone** | After people stop drawing, all browsers hold identical shapes | F2 | 🟢 |
| FN-3 | **Smooth** | 20 people, 5 drawing, 2,000 shapes: 95% of frames under 33 ms | F3, F6 | 🟢 p95 17 ms, every frame under 33 ms (headless Edge, 13 Dec 2026) |
| FN-4 | **Fast first page** | Home is under 250 KB compressed, MUI included, and does not load the editor | F1 | 🟢 |
| FN-5 | **Fast board** | First visit under 3 s, later visits under 1.5 s, with 1,000 shapes. Excalidraw alone is about 1 MB compressed | F2, F6 | 🟢 0.8 s first visit, 0.2–0.3 s later (built image, same machine) |
| FN-6 | **No internet needed** | Zero requests to any other server, enforced by a Content Security Policy | F0, F6 | 🟢 No request to another server in any check of the built image |
| FN-7 | **Browsers** | Latest two versions of Chrome and Edge. Others may work, but we do not test them; problems are handled as issues | F6 | 🟢 Edge passes in the automated checks; Chrome checked by hand (December 2026) |
| FN-8 | **Plain HTTP works** | Everything above works on `http://server:8080` too, with simple replacements for what browsers block there | F4, F6 | 🟢 Drawing, images and Help work at `http://<LAN address>:8080` |
| FN-9 | **Accessible** | Our own screens work with the keyboard alone, with WCAG AA contrast. Screen readers are supported by the MUI components we use, but not a requirement and not tested | F5, F6 | 🟢 Contrast and the home page checked by script in both themes; keyboard on every screen checked by a contributor (December 2026) |
| FN-10 | **Tested** | The rules in `core` have automated tests that run without React, a browser or a network | always | 🟢 |
| FN-11 | **Few packages** | At run time only React, MUI (with Emotion), Lucide icons, Excalidraw, SignalR and React Router. A new one needs a reason | always | 🟢 |
| FN-12 | **Room to draw** | The board page adds no bars or panels of its own. The only exception is the thin bar during a presentation | F2, F3 | 🟢 |
| FN-13 | **Safe** | Names and board titles are always shown as text, never as HTML | always | 🟢 |

---

## 5. Decisions

Versions are the current ones, checked on 2026-12-12.

| # | Decision | Why |
|---|---|---|
| FD1 | **React 19, TypeScript 7 (strict), Vite 8, pnpm 12** | Excalidraw is a React component. `any` is not allowed, so the compiler finds many mistakes before a test does |
| FD2 | **A plain static site**, no server-side rendering | nginx in our image already serves it. Nothing else to run |
| FD3 | **`@excalidraw/excalidraw` 0.18.0-0d9da45, an exact build from Excalidraw's `next` channel**, used only through its public API | The last release, 0.18.1, is from April 2026. Excalidraw publishes `next` from its main branch several times a week, with sticky notes, lasso selection, a minimap and more. It is before 1.0, so any update may break us. We update on purpose, not by accident, and check the list in section 10 each time. The newest build: `pnpm view @excalidraw/excalidraw dist-tags.next` |
| FD4 | **No state library.** Live state is in small plain classes that React subscribes to | The state that matters is the connection and the drawing. Neither belongs to React |
| FD5 | **MUI 9 with our own theme, and Lucide icons** | Good dialogs, menus and keyboard support without writing them ourselves, and the maintainer knows it. On the board page we use it only for our few icons and dialogs |
| FD6 | **Biome** to check and format the code | The frontend's `dotnet format`. The more common tool, ESLint, needs a plugin to read TypeScript, and that plugin (`typescript-eslint`) calls compiler functions that TypeScript 7 no longer has |
| FD7 | **The folder rules are checked by the linter** (section 6) | A rule nobody checks is forgotten in a month |
| FD8 | **Development goes through Vite's proxy** to `localhost:5000` | Same origin as in production, so no CORS setup |
| FD9 | **Ship all of Excalidraw's fonts. The image has no size limit** | Excalidraw gets a missing font from a public CDN, which breaks FN-6. The fonts are 14 MB, of which 13 MB is one font for Chinese and Japanese |
| FD10 | **English only, with Excalidraw's own menus in the browser's language** | Translation can be added later. Until then it would only slow us down |
| FD11 | **Everyone on a board has the same rights**: draw, present, rename, hide and restore | There are no accounts, so a board has no owner |
| FD12 | **Vitest** for the tests, with our own small fakes | It uses our Vite setup. `happy-dom` imitates a browser for the one test file that needs Excalidraw. Fakes we write ourselves behave like the real thing and are easy to read |

---

## 6. Structure

The same idea as the backend: the important logic is in the middle and knows
nothing about the outside.

```
frontend/src/
├── core/           rules: what to send, what to accept, when to reconnect
│   ├── sync/       drawing, presence, follow, files
│   └── ports.ts    interfaces: BoardConnection, BoardApi, SceneEditor, Clock
├── infra/          the outside world: SignalR, fetch, localStorage
├── features/
│   ├── home/       create, search, recent
│   └── board/      the page, the Excalidraw adapter, dialogs
├── ui/             theme and shared dialogs
├── testing/        fakes for the tests: server, editor, clock
└── app/            start-up: creates everything and connects it; routes
```

| Folder | May use | Must not use |
|---|---|---|
| `core` | nothing but itself | React, Excalidraw, SignalR, `fetch`, `window` |
| `infra` | `core` | `features`, React |
| `ui` | React, MUI | `core`, `infra`, `features` |
| `features` | `core`, `ui` | `infra`, other features |
| `app` | everything except `testing` | |
| `testing` | `core` | Used only by tests |

**SOLID and DRY, in practice**

- **One job per file.** A component shows things; a class in `core` decides
  things. If a component needs an `if` about versions or reconnecting, that `if`
  is in the wrong place.
- **Depend on interfaces.** `core` asks for a `BoardConnection`. It doesn't know
  that SignalR exists.
- **Small interfaces.** The presence code gets `sendPresence`, not the whole
  connection.
- **One place for each fact.** Server types, limits and event names are written
  once. Merging is left to Excalidraw's `reconcileElements`. `core` only compares two
  versions, to know what to send.
- **Not too much.** Two similar lines are fine. We share code when the same
  *reason to change* appears twice.

**Tests.** `core` gets its connection, editor and clock from outside, so a test
passes in fakes from `src/testing`. It can open a board for two people, drop the
connection, move the clock 5 seconds and check what each of them sees. A test is
next to the file it tests and describes what a person notices:

```ts
it('shows what one person draws to the other', async () => {
  const ann = await openBoard(server, clock, 'Ann');
  const bob = await openBoard(server, clock, 'Bob');

  ann.editor.draw(createShape('circle'));
  await clock.advance(MOMENT);

  expect(bob.editor.getShape('circle')).toEqual(createShape('circle'));
});
```

How we merge other people's shapes is tested with the real Excalidraw code. React
components and how the editor behaves are checked in real browsers (section 9).

---

## 7. How live drawing works

<p align="center">
  <img src="images/live-drawing.svg" width="900"
       alt="In the browser, Excalidraw reports a change to ElementSync in core, which sends only the newer shapes through the SignalR connection. The server sends one combined update every 100 ms, which ElementSync merges into the drawing without adding it to my undo history.">
</p>

1. **Sending.** When something changes, `ElementSync` compares each shape's
   version with the last one the server confirmed and sends only the newer ones,
   at most every 50 ms and one message at a time. A shape counts as sent when the server has **answered**,
   not when we called send. That is what makes FN-1 possible.
2. **Receiving.** Updates are merged with `reconcileElements` and applied with
   `CaptureUpdateAction.NEVER`, so they never enter my undo history. Excalidraw
   ignores an update to the shape I am editing, so it is tried again afterwards.
   When two people change the same shape at once, one version wins as a whole.
3. **A gap** in the sequence numbers means we missed something, so we join again
   and get only the difference.
4. **Reconnecting** waits a random 0–5 s first, then longer each time, so a
   restarted server isn't hit by everyone at once. After joining we send every
   shape that is newer here than on the server.
5. **Shapes that disappear without being deleted** come back from the server. Nothing is
   ever deleted for everyone unless someone deletes it. Opening a file therefore marks
   the old shapes as deleted, which can be undone.
6. **Order.** Two people who add a shape at the same moment get the same place in the
   order, and Excalidraw then moves one. Only the browser that last changed that shape
   sends the move.
7. **Images** are uploaded before the shape that uses them is sent, so nobody
   gets a shape without its image. When the server is busy or gone, the upload is
   tried again every 5 seconds. An image the server refuses is removed from the board,
   with a message that says why.
8. **Undo and images.** Excalidraw 0.18.1 did not record an added image as a step of
   its own. The `next` build does: one undo removes the image and nothing else
   (checked in Edge, December 2026). Check it at every Excalidraw update.

**Saving and leaving.** The server writes changes to the database within **10
seconds**, and about a second after the last person leaves. So closing the tab is
already safe once a change has reached the server, unless the server crashes in
that moment. We still warn, as follows:

- If changes are not in the database yet, the browser asks before closing. **Its
  text is fixed by the browser**, for example "Changes you made may not be saved";
  no website can change it.
- At the same moment we ask the server to save now, and show our own message on the
  page: "Your latest changes are still being saved. Please keep this page open for
  a moment." It disappears when saving is done, usually after a second or two.
- **Going to the home page** waits for the save and then continues by itself. When
  offline, it asks first.
- Only my own unsaved work causes a warning, not what others drew.

**Presenting.** Viewers see the presenter's view, fitted to their own screen, and
cannot move, zoom or draw until it ends. There is no login, so this is a courtesy
and not a security feature: anyone can still close the tab.
If the presenter's connection drops for a moment, the presentation continues when it
is back, unless the server has already ended it. While a viewer is offline, their
view is not locked.

**Limits to respect.** The server refuses presence over 2 KB, and about 70
selected shapes already reach that. We therefore share at most 50 selected
shapes. Large pastes are split so that each message stays under 1 MB.

**Others' data is checked.** There is no login, so a cursor or a view from another
browser may be anything. `core/people.ts` reads only what it knows and ignores the rest.

---

## 8. Server additions

Each one is a small change with tests. `architecture.md` is updated together with
the code.

| # | Addition | Why it is needed |
|---|---|---|
| S1 | **Search matches the start of words**, so "spr" finds "Sprint plan" | Done in F1. With whole words only, results would stay empty while typing. Checked on MySQL, MariaDB and SQLite: all three can do it |
| S2 | **A `Saved` event**, the saved position in the join answer, and a **`SaveNow` method** (limited, so it can't flood the database) | Done in F2. Without it, a browser knows that the server received a change, but not that it is in the database |
| S3 | **`StartPresenting` and `StopPresenting`**: one presenter per board, announced to everyone and to people who join later, and ended when the presenter leaves | Done in F3. Without it, the server can only move everyone once |

---

## 9. Milestones

Each one ends with something you can open and try. "Done" means the list works in
real browsers against the real server (run locally, without Docker) and the code
checks are clean. The Docker image is built and checked again in F6, or when asked.

| | Milestone | Done when | Status |
|---|---|---|---|
| **F0** | **Foundation**: project setup, folder rules, MUI theme, proxy, Docker stage with fonts, CI, frontend rules in `AGENTS.md` | `docker compose -f dev-compose-sqlite.yml up --build` shows our page and an empty Excalidraw board, and the browser makes no request to another server | 🟢 |
| **F1** | **Home and boards**: landing page with animation, create, hide, copy link, search (S1), recent, name prompt, opening a board and its errors | You can create a board, find it again, and open a saved drawing. What you draw is **not saved yet** | 🟢 |
| **F2** | **Live drawing**: send, receive, reconnect, save icon and leave warning (S2) | Two browsers draw together. Turn Wi-Fi off, keep drawing, turn it on: both show everything. The same after a server restart | 🟢 |
| **F3** | **People**: cursors, laser, selection, idle, follow, bring everyone here, present (S3) | You can present a drawing to the team | 🟢 |
| **F4** | **Images** | Paste a screenshot and others see it, also on plain HTTP | 🟢 |
| **F5** | **Board care**: rename, hide or show, copy, delete, snapshots, safe import, phone view | You can bring back last night's drawing without help | 🟢 |
| **F6** | **Ready to show**: speed with many people and shapes, Chrome and Edge, keyboard, security policy, README screenshots | Every target in section 4 is measured, and the README no longer says that features are missing | 🟢 |

**F2 is the heart and the hardest part.** It gets the most time. After F2 the team
can start using it. **After F6 it is ready to announce.**

**Checking.** The rules in `core` and the server additions have automated tests. For
each milestone, two or more real browsers are also driven with scripts kept outside
the repository, followed by a short list of things to try by hand.

**F6 measurements (13 December 2026).** The built image ran in Docker, limited to 2
CPUs and 4 GB, with SQLite. Headless Edge drove the pages; simulated people joined
over SignalR and drew real Excalidraw rectangles. Plain HTTP was checked at the
laptop's LAN address, where the page is not a secure context. Everything ran on one
laptop, so the times include its own load.

---

## 10. Risks

| Risk | What we do |
|---|---|
| **The tests use a fake editor and a fake server**, which can differ from the real ones | Keep the fakes small, and check every milestone in real browsers too |
| **The locked view is our own work.** Excalidraw has no setting for it, and even its view-only mode lets people move around | Works since F3: the editor is `inert` and gets no keys, and the view is put back if it still moves. Checked by hand with the `next` build. Check it at every Excalidraw update |
| **Our icons next to `?`** depend on how Excalidraw lays out its corner | They are items in Excalidraw's bottom-right `Region`, so it spaces them like its own `?`. Keep the placement in `BoardEditor.tsx`, and check it at every Excalidraw update |
| **The leave warning may appear often**, because a board being drawn on is nearly always a few seconds behind | Saving starts as soon as someone tries to leave. If it still annoys people, warn only for changes that have not reached the server |
| Excalidraw changes its API | Exact version (FD3). Only one folder, `features/board`, touches it. The `next` build of December 2026 changed following: Excalidraw only reports that someone wants to follow or stop, and `BoardEditor` keeps whom we follow and passes it as `userToFollow` |
| The newest Vite and TypeScript with an older Excalidraw build | Works since F0. If TypeScript 7 causes trouble later, we go back to 6 |
| Many people drawing makes the browser slow | Apply updates once per frame, and measure at F3, not only at the end |
| Excalidraw features that need the internet | See the list below |

**Excalidraw without the internet** (checked in F0, in Edge)

| Feature | What happens |
|---|---|
| Images on plain HTTP | Work. Excalidraw logs an error because `crypto.subtle` is missing there, then gives the image a random id instead of a hash |
| Fonts, including Chinese and Japanese | Come from our server. The build also removes the address of the public CDN from Excalidraw's code |
| Mermaid diagrams, PNG export | Work |
| SVG export | Works. The file is about 150 KB larger, because shrinking the fonts needs `eval`, which our security policy forbids |
| Web pages inside a board (YouTube, Figma, ...) | Switched off: they need other servers |
| "Browse libraries" | Opens Excalidraw's public site in a new tab, without the link to the board. Adding a library from there does not work yet. We keep the button, because libraries are worth supporting later |
| Links to GitHub, X, Discord, YouTube, the blog and the documentation | Removed from the menu and the Help window. Everything else in both stays. The Help links are hidden by their CSS class, so check them at every Excalidraw update (checked with the `next` build: none visible) |
| AI features | Switched off |
| "Browse more fonts" (Google Fonts) | Not switched on: it needs Excalidraw's `fontProviders` setting, which we do not pass |
| Sticky notes, lasso selection, bucket fill, "Draw to shape", minimap | Work. Sticky notes are saved and shown to others like any other shape (checked with the `next` build, in Edge) |
