MessageBoard
============

Edit `board.json` to control the panel players see.

Basic flow:
- `enabled` turns the whole panel on or off.
- `showOnJoin` decides whether it opens automatically.
- `tabs` is the panel itself.
- Each tab contains a list of `blocks`.

Top-level template:
{
  "schemaVersion": 1,
  "enabled": true,
  "showOnJoin": true,
  "openDelayMs": 500,
  "title": "Welcome to OPL",
  "subtitle": "Server info and links",
  "footerNote": "Press F12 to open this again later.",
  "tabs": []
}

Each tab needs:
- `id` : a unique id like `about` or `rules`
- `label` : the button text on the left
- `blocks` : the content shown when that tab is open

Minimal tab example:
{
  "id": "about",
  "label": "About",
  "blocks": [
    { "type": "heading", "text": "Welcome" },
    { "type": "paragraph", "text": "Thanks for joining the server." }
  ]
}

Block types:
- `heading` : `text`, optional `tone`
- `paragraph` : `text`
- `bulletList` : optional `title`, `items`
- `ruleList` : optional `title`, `ruleItems`
- `buttonRow` : optional `title`, `buttons`
- `divider` : no extra fields
- `spacer` : `height`
- `collapsibleSection` : `title`, optional `tone`, `defaultExpanded`, `blocks`
- `announcementBox` : `title`, `text`, optional `tone`

Tone values:
- Named tones: `info`, `success`, `warning`, `error`, `neutral`
- Hex colors also work: `#4DB6FF`, `#FFAA00`, `#7ED957`

Examples:
{
  "type": "announcementBox",
  "tone": "warning",
  "title": "Tonight's Maintenance",
  "text": "Servers restart at 9:00 PM."
}

{
  "type": "collapsibleSection",
  "title": "League Rules",
  "tone": "#4DB6FF",
  "defaultExpanded": true,
  "blocks": [
    { "type": "paragraph", "text": "Explain the rule set here." }
  ]
}

{
  "type": "buttonRow",
  "title": "Links",
  "buttons": [
    { "label": "Discord", "url": "https://example.com/discord" },
    { "label": "Rules", "url": "https://example.com/rules" }
  ]
}

Quick tips:
- Keep valid JSON: commas matter, and all text must be in quotes.
- If something is just body text, use a `paragraph`.
- Use `announcementBox` for callouts you want to stand out.
- Use `collapsibleSection` for longer content you want players to expand.
