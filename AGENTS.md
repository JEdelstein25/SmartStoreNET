## Migration

Migration Tracker: https://migration-tracker--amp.onamp.dev

This repository is being migrated: SmartStoreNET, from .NET Framework 4.7.2 with ASP.NET MVC 5 and Entity Framework 6 to .NET 10 with ASP.NET Core and EF Core. Agents work on the migration through the code-migration plugin. The Migration Tracker at https://migration-tracker--amp.onamp.dev is the shared record: the brief, the sections, their issues, the decisions, and the dashboard people watch. Read it with `migration_state` at the start of every turn, because people and other threads change it.

### Threads

- The Space directs the migration. It starts the lead and the section planners, and shows their posts to people.
- The lead (`code-migration:lead`) owns the brief, the sections, the dependencies between sections, and the decisions that span them, and starts one worker per ready issue with `create_thread`.
- A section planner (`code-migration:planner`) surveys one section and writes its issues, then stops until the lead or a person asks it to revise the plan.
- A worker (`code-migration:worker`) does one issue, reports to the lead, and starts no threads.

Load the skill your first message names before you do anything else.

### Environment

Every orb of this repository starts ready to build, test, and run both the legacy and the new system, through `.agents/setup` and `.amp/services.yaml`. Change them with the `code-migration:environments` skill, in the same PR as the change that needs it. The legacy app runs on Windows and is checked through the Azure Windows VM recorded in the "Services and dev instances" note.

### Rules for every thread

- Report to the thread that started you with `send_thread_message`. Also record status, results, and findings in the tracker, because people follow the migration on its dashboard.
- Ask people with `migration_ask`, which records the answer in the tracker and shows `body` with the question: `when: "now"` when the answer changes your next step and someone is likely watching, otherwise `when: "later"` with a `defaultAnswer`, and keep working on the default. Put the evidence and your recommendation in `body`. The one exception is the lead's intake, split, and execution questions, which its skill asks together with `ask_user_choice`.
- The "Services and dev instances" note on the migration says where each dev service runs. Ask the lead instead of changing a placement yourself.
- Credentials come from Amp secrets and never go into the tracker, a commit, or a report.
