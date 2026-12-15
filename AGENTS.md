# s&box RE Engine mount

This fork of Facepunch/sbox-mounts targets RE Engine games installed locally through Steam.

## Commits

- Keep the user's Git author identity. End every new agent-assisted commit, including squash and merge commits you create, with a blank line followed by this exact trailer:

  ```text
  Co-authored-by: Codex <codex@openai.com>
  ```

- Before pushing, inspect every outgoing commit with `git log --format='%h %s%n%(trailers:key=Co-authored-by)' origin/main..HEAD`. Fix missing credit on your own unpublished commits. Preserve upstream history and existing co-authors.

## Implementation and verification

- Follow the existing mount layout and [Mount API](https://sbox.game/dev/doc/game-mounts/). Keep shared RE Engine readers separate from game-specific paths and version handling.
- Read installed game files in place. Never commit game archives, extracted assets, or machine-specific paths.
- Validate offsets, lengths, and format versions before allocating or reading. Test readers with small synthetic fixtures, including truncated inputs.
- For runtime changes, verify discovery and loading in s&box with an installed game and check the missing-game case. Report what you tested and any unavailable dependencies. Only mark features supported in the README after verification.
