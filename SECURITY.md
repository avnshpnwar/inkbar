# Security

## Reporting a problem

Please **do not open a public issue** for a security problem. Use
[Report a vulnerability](https://github.com/avnshpnwar/realtime-excalidraw-collab/security/advisories/new)
on GitHub instead. Only the maintainers can see it.

Tell us what you did, what happened, and what an attacker could gain. This is a
volunteer project, so we cannot promise a response time, but security reports
come first. Fixes go into the latest version only.

## What is not a vulnerability

InkYard has **no login, by design**. These are expected:

- Anyone who can reach the server can create boards and search board names.
- Anyone with a board's link can read, edit, rename, copy, restore and delete it.
  A deleted board
  [can be brought back](docs/operations.md#bring-back-a-deleted-board) for 30 days.
- Display names are not checked, so people can use any name.
- Whoever runs the server or its database can read every board. There is no
  end-to-end encryption.

Run it on a private network or behind a VPN. See
[Who can reach it](docs/operations.md#who-can-reach-it).

## What is

For example:

- reading or changing a board without knowing its id;
- running script in someone's browser through an uploaded file;
- SQL injection, or reading files from the server;
- one client crashing the server or getting past its size limits.
