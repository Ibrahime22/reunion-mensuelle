# Monthly Meeting: management software for an association

[![Tests](https://github.com/Ibrahime22/reunion-mensuelle/actions/workflows/tests.yml/badge.svg)](https://github.com/Ibrahime22/reunion-mensuelle/actions/workflows/tests.yml)
[![Version](https://img.shields.io/github/v/release/Ibrahime22/reunion-mensuelle?label=version)](https://github.com/Ibrahime22/reunion-mensuelle/releases/latest)
[![MIT License](https://img.shields.io/badge/license-MIT-blue)](LICENSE)

[Français](README.md) · **English**

Complete software for an association that meets every month: members, meetings, dues, cash box, solidarity funds and member communication. It was built for a Guinean group (meeting on the first Sunday of each month, GNF currency, members at home and in the diaspora) and runs on iPad, Mac, Windows PC and phones.

![QR code attendance and voting on a phone](docs/captures/demo.gif)

*QR code attendance, then live voting from members' phones.*

![Home](docs/captures/accueil.jpg)

## Features

**Members**
- Registration with a unique ID (initial of the last name + 5 digits), per-member dues, duplicate warning
- Full record: payments, attendance, fines, loans; message language (French or English)
- Self-registration through a link sent by WhatsApp or SMS, approved by the committee; profile photo and father's name
- An account for each member (member ID + password they choose), temporary password issued by the president
- **Register all members from Excel**: a template with the registration form's fields, every row checked before registering
- **Members living abroad**: country list with dialling code, city, meeting time in the member's local time, dedicated filter
- **Printable member list** (PDF or Excel) with attendance, absences and regularity (regular, irregular, often absent)

**Member space (phone)**
- Home, Dues, Meetings, Documents and Profile tabs; installable on the home screen
- Orange Money / Mobile Money payment declared by the member, confirmed by the treasurer, automatic receipt
- Absence notice in advance, contact-detail corrections approved by the secretary
- Yearly statement (PDF), minutes and decisions, .ics calendar with a reminder the day before
- Notifications (vote, announcement, reminder, payment confirmed), signed-in devices and "Sign out everywhere"

**Meetings**
- The year's meetings created automatically, countdown, live Guinea time
- Attendance, excused absences, alert after several absences in a row
- **Meeting in progress, step by step**: sign-in, payments, topics and votes, closing and shared report
- Timed agenda, decisions with owner and due date, minutes as PDF
- **Full report of each meeting** (PDF): attendance, dues and expenses of the day, cash before and after, decisions and votes
- QR code attendance (the code changes every 30 seconds)
- Secret online voting from the phone, show-of-hands votes from the room, board elections

**Money**
- Monthly dues, arrears, WhatsApp and SMS reminders, PDF receipts
- **Advance payment** (3, 6 months, a whole year, up to 24 months) with the date of each meeting covered on the receipt
- Orange Money / Mobile Money reference, refused if it has already been used
- Real-time cash box, attached invoices, budget by category, year-end forecast
- Solidarity collections (funeral, wedding, birth), fines, loans with repayment schedule
- Treasurer's report, annual report (PDF) and yearly workbook (Excel)

**Operations**
- 4 roles: president, treasurer, secretary, auditor (read-only)
- Live updates on every open screen, Web Push notifications
- Offline mode with a duplicate-free sync queue
- Encrypted nightly backup off the server, alerts to the president, one-command update
- Interface, documents and messages in French and English; dark mode; larger text

| Meeting and agenda | QR code attendance |
|---|---|
| ![Meeting](docs/captures/reunion-points.jpg) | ![QR code](docs/captures/emargement-qr.jpg) |
| **Solidarity collections** | **Dues chart** |
| ![Collections](docs/captures/caisse-collectes.jpg) | ![Chart](docs/captures/cotisations-graphique.jpg) |
| **Dark mode** | **English interface** |
| ![Dark mode](docs/captures/sombre.jpg) | ![English](docs/captures/anglais.jpg) |

**Member space on a phone**: home, Orange Money payment, documents.

![Member space](docs/captures/telephone.jpg)

*Names and amounts in the screenshots are demo data.*

## Technologies

| Part | Technologies |
|---|---|
| Server | C#, .NET 10, ASP.NET Core (minimal API), Server-Sent Events |
| Database | SQLite (Microsoft.Data.Sqlite) |
| Website | JavaScript (ES modules, no framework), HTML, CSS, PWA (service worker) |
| Windows app | WPF (.NET 10), MVVM, XAML |
| Security | Server-side role checks, PBKDF2, TOTP (two-factor authentication), HttpOnly/SameSite cookies, CSP, rate limiting |
| Documents | PDF and Excel generators written in the project |
| Tests | xUnit (50 business-rule tests), Playwright (66 end-to-end steps), GitHub Actions |
| Deployment | Docker Compose, Caddy (automatic HTTPS), Bash update script with rollback |

About 13,700 lines of code: 8,068 C#, 3,389 JavaScript, 1,890 XAML, 323 CSS.

## Architecture

```
Devices (iPad, Mac, Windows, phones)          Members (personal page)
                 │                                     │
                 └───────────── HTTPS (Caddy) ─────────┘
                                  │
                   ASP.NET Core server (.NET 10)
        role-based API · real time · PDF/Excel · notifications
                                  │
            SQLite ─── encrypted nightly backup (S3 or folder)
```

| Project | Contents |
|---|---|
| `ReunionMensuelle.Core` | Models, business rules, database, services, documents |
| `ReunionMensuelle.Serveur` | API, notifications, SMS, backups, alerts, website (`wwwroot`) |
| `ReunionMensuelle` | Windows app (WPF) |
| `ReunionMensuelle.Tests` | Business-rule tests |

## Getting started

With the .NET 10 SDK:

```bash
dotnet run --project ReunionMensuelle.Serveur
```

Then open http://localhost:5080 and create the president's account with the setup code shown in the terminal.

Tests:

```bash
dotnet test ReunionMensuelle.Tests
```

They also run automatically on GitHub on every push (Linux for the rules and the server, Windows for the WPF app).

The latest ready-to-install version can be downloaded from [Releases](https://github.com/Ibrahime22/reunion-mensuelle/releases).

Server installation (Docker, HTTPS, backups, alerts, updates), in French: [docs/INSTALLATION.md](docs/INSTALLATION.md).

## How the project is run

The project follows Scrum: backlog, sprints and tasks are in [Issues](https://github.com/Ibrahime22/reunion-mensuelle/issues) and [milestones](https://github.com/Ibrahime22/reunion-mensuelle/milestones). See also [docs/SCRUM.md](docs/SCRUM.md) (in French).

## License

[MIT](LICENSE)

## Author

**Ibrahima Diallo**, software developer
[LinkedIn](https://www.linkedin.com/in/ibrahima-diallo-31b52b160) · [Portfolio](https://portfolio-ibrahima-diallo.vercel.app)
