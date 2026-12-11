# Arabic Diraco — website style (the house style)

**This is the style of the website. Do not go back to the old style.**
The old look (dark-blue `#0E2A3F` buttons, 4px corners, outlined grey
inputs, boxes with grey borders, blue-tinted shadows) is retired. Any
change to the web app (`apps/web`) must follow this page. If a request seems
to need something else, ask the owner first. Don't quietly restore old values.

Look and feel: clean, tight and neutral, like a modern dashboard. Near-black
ink on white, light-grey filled controls, pill tabs, white cards with a soft
shadow, generous but consistent rounding.

The brand kit (`ArabicDiraco/ArabicDiraco.kitpack`) still governs the
**logo, logo colours and fonts**. Its "Diraco Navy" is for the logo and
print, not for website buttons or text.

## Where it lives

All tokens and shared classes are in `apps/web/src/app.css`. Use the
tokens. Don't hard-code colours, radii or shadows in components.

| Token | Value | Use |
|---|---|---|
| `--ad-navy` / `--ad-ink` | `#121417` | Headings, primary text, primary buttons, active tab/chip |
| `--ad-text` | `#1d2026` | Body text |
| `--ad-muted` | `#6b7079` | Secondary text, labels |
| `--ad-fill` | `#f4f4f6` | Input fields, secondary buttons, inactive chips/tabs |
| `--ad-fill-hover` | `#ebebef` | Hover on filled controls |
| `--ad-band` | `#f5f5f7` | Grey sections and panels |
| `--ad-line` | `#ebecef` | Dividers (use sparingly) |
| `--ad-card-line` | `#eeeef1` | Hairline around white cards |
| `--ad-palm` | `#4d74a4` | Links and small accents only (not buttons) |
| `--shadow-md` | `0 1px 2px rgba(16,18,24,.04), 0 8px 24px rgba(16,18,24,.06)` | Cards |
| `--shadow-lg` | `0 2px 4px rgba(16,18,24,.04), 0 16px 40px rgba(16,18,24,.09)` | Card hover, floating panels |
| `--radius-sm/md/lg/xl` | `6 / 10 / 14 / 18px` | Corners. **Never 4px.** |

Shadows and greys are neutral. Never blue-tinted (`rgba(14, 42, 63, …)` is the old style).

## Components

- **Primary button** (`.ad-btn`): `--ad-ink` background, white text, 12px corners, no shadow, hover `#2a2e35`.
- **Secondary button** (`.ad-btn--outline`): `--ad-fill` background, no border, ink text.
- **Inputs** (`.ad-input`, search): `--ad-fill` background, no visible border, 12px corners; on focus white with a soft `#cfd1d6` border and a 4px `rgba(18,20,23,.06)` ring.
- **Chips and tabs** (`.ad-chip`, `.mk-tabs`, news categories): pill (`999px`), `--ad-fill`; active one is `--ad-ink` with white text.
- **Cards** (`.ad-card`): white, 16px corners, `--ad-card-line` hairline, `--shadow-md`; hover raises to `--shadow-lg`. No coloured hover borders.
- **Tables** (`.mk-table`): rows separated by a 1px **dashed** `--ad-line`; numbers use tabular figures.
- **Labels/kickers** (`.ad-kicker`): 11px, semibold, uppercase, `letter-spacing: .06em`, `--ad-muted`.
- **Headings**: Plus Jakarta Sans, `letter-spacing: -0.015em`.
- **Alerts**: 12px corners, tinted background, no thick left border.

## Mobile (≤ 640px)

- Page gutter is `1.25rem` (20px). Text, cards and controls start on that line.
- Large cards and big pictures run **edge to edge** (`margin-inline: -1.25rem`) with **square corners**, and their content keeps the 20px text line (`padding-inline: 1.25rem`). Examples: meeting cards and meeting page cover/registration, news cover stories, home featured program, radio on-air card, featured podcast, the Luma registration form.
- Small thumbnails and horizontal swipe rows keep their own rounded cards.
- No popups or dialogs for flows that can live on the page (e.g. Luma registration is inline).

## Checklist before you push a UI change

1. Only tokens from `app.css`, no new hex colours, no `4px` radius, no blue-tinted shadows.
2. Primary actions are near-black, secondary actions are grey-filled.
3. Check on an iPhone-sized viewport (390px): content on the 20px line, big cards full width, no sideways scroll.
