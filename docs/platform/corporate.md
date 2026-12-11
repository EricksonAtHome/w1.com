# Corporate structure (DIRACO 3.0 §2, phase G3)

Who owns which company of the group, who runs and represents each one, which resolutions were adopted, and which
dates the companies must not miss. Built on the legal entities of phase E1: every company of the group is a
`LegalEntity`; people and companies outside the group are **parties**.

A holding company does not get its subsidiaries' permissions. Every company has its own permission resource
(`corporate:{entity}`), and seeing the holding does not mean seeing its subsidiaries.

## Pieces

| Piece | Where |
|---|---|
| Tables | `CorporateProfiles`, `CorporateParties`, `CorporateOwnerships`, `CorporateAppointments`, `BoardResolutions`, `GovernanceCalendarItems` (`Domain/Entities/CorporateEntities.cs`) |
| Migration and database guards | `CmsMigrator` migration `20261211_11_corporate_structure` |
| Rules: holdings, cycles, group interest, recurrence | `Application/Corporate/CorporateStructureMath.cs`, `CorporateModel.cs` |
| Parties, profile, holdings, offices, structure chart | `Application/Corporate/CorporateService.cs` |
| Resolutions, adoption through approval, governance calendar, module | `Application/Corporate/CorporateGovernance.cs` |
| API | `Api/Controllers/v1/CorporateController.cs` (`/api/v1/corporate`) |
| Events | `corporate.ownership.changed`, `corporate.appointment.changed`, `corporate.resolution.adopted` (see [events.md](events.md)) |
| Admin pages | Legal → Corporate structure (`/legal/structure`, `/legal/structure/{entity}`) |
| SDK | `client.corporate` (`packages/arabicdiraco-sdk-typescript/src/corporate.ts`) |

## Permissions

| Resource | Actions | Meaning |
|---|---|---|
| `corporate:{entity}` (or `corporate:*` for all) | read | See the company's owners, offices, resolutions and calendar |
| | update | Record holdings and offices, draft resolutions, keep the calendar |
| | publish | Ask for a resolution to be recorded as adopted (always through an approval request) |
| `corporate-parties` | read, create, update | The list of people and organisations outside the group |

- The menu item appears for anyone who may read at least one company's record.
- An owner that is a group company the reader may not see is shown only as a percentage ("hidden"), without name or
  evidence. The structure chart leaves such companies out and says so.
- The names of parties holding shares or offices are shown to anyone who may read that company's record: this is
  the shareholder register and the list of officers.

## Rules

- **Holdings have a history.** A holding runs from a start date and ends on an end date; nothing is overwritten. On no
  day may the holdings of a company add up to more than 100 % (checked over the whole period of the new or changed
  holding, not just today). Votes default to the share percentage.
- **No circles.** A company can't hold, directly or through others, a company that holds it, on any overlapping day.
- **Concurrent edits.** Each change to a company's owners raises its `StructureVersion`; two people saving at the same
  time get `STRUCTURE_CHANGED` instead of a silent overwrite.
- **Group interest** is calculated, not stored: for each company, the share the top companies hold through every path
  (multiply along a path, add the paths), per day, rounded to four decimals. Example in the dev data: Leasing is held
  50 % by Insurance (80 % held by Holding) and 25 % by Automotive (100 % held by Holding): 40 % + 25 % = 65 %.
- **Offices** have a role (director, chair, managing director, secretary, authorised representative, auditor,
  supervisory director) and signing authority (none, alone, jointly). An auditor can't sign. An office is held by a
  party or by another group company (a corporate director), never both.
- **Resolutions** (board or shareholders) are drafted and edited freely. They are recorded as adopted only through an
  approval request (operation `corporate.resolution.adopt`, high impact) decided by someone else; the person who asked
  can't approve. The request stores a SHA-256 digest of the text; if the draft changed after the request, the approval
  fails with "changed". On adoption the resolution gets the company's next number and an event is published.
- **Adopted resolutions never change.** The service refuses it, and on PostgreSQL triggers refuse any update of an
  adopted resolution's content, number or status, any delete, a number on a draft, an adoption without a number, and
  `TRUNCATE`. A draft or withdrawn resolution stays editable or deletable by the database.
- **Governance calendar.** Dates per company: board and shareholders' meetings, filings, licence renewals, other.
  Items can repeat monthly, quarterly or yearly; marking one done creates the next. Open items before the chosen
  period stay visible as overdue. Two kinds of dates are added from other records and can't be edited here:
  - an office with an end date today or later ("Office ends"), shown to anyone who may read the company;
  - an approved regulatory requirement of the company's products that expires in the period, shown only to those who
    may read that product's regulatory register, with a link to it.

## Not built yet (G3b)

Intercompany agreements and transactions, consolidated reporting, corporate documents, director responsibilities
beyond a text field, and switching the admin between the holding and one subsidiary. See
`docs/autonomous/KNOWN_ISSUES.md`.
