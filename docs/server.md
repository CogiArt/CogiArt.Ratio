# Ratio on a Linux server

State: Ratio is installed with the server scripts of CogiArt.Common (`common/CogiArt.Common/deploy/server`, README there), which
bring the unit, the Caddy site, the release switch with rollback, the nightly backup and the restore. CI rehearses this on a
throwaway Ubuntu machine with the real Ratio (`deploy/test/rehearsal.sh`).

**Ratio calls only apps on this computer.** On a server it reaches none until its administrator names them (below). The rehearsal checks that a memory entry comes through upgrade,
backup, restore and rollback.

## Server mode

The default is the local mode (this computer only). `Ratio:Hosting:Mode=Server` switches to the server mode of CogiArt.Common; an
unknown value stops the start.

| Setting | Meaning |
|---|---|
| `Ratio:Hosting:PublicOrigin` | the public https address, required |
| `Ratio:DataRoot` | data folder (key ring, setup code) |
| `Ratio:Hosting:SetupCodeFile` | file of the one-time setup code; default `<DataRoot>/setup-code` |
| `Ratio:Hosting:AllowedPrivateEndpoints` (list) | a local AI inside the network, each as host or address **with port** |
| `Ratio:Hosting:SameMachineHosts` (list) | public host names of apps on this server that Ratio may call; default none |
| `Ratio:Hosting:FrameOrigins` (list) | exact origins of a page that shows Ratio together with other apps; default none. Works in both modes |
| `Security:KeyRingCertificatePath`, `...Password` | required on Linux; setup creates both |

The library refuses every unsafe combination before the start. The first setup asks for the setup code and forces an authenticator
app. A server refuses the addresses of AI models and cloud speech recognition that lead into its own network, except the listed
entries. The local speech service (`Speech__LocalSttUrl`, for example `http://127.0.0.1:5095/`) is set by the administrator, has a
client of its own outside this guard and needs no entry. The same holds for the address of a local text cleanup (`Speech__CleanupUrl`),
which Ratio does not ask today. `/health` says `Degraded` while requests arrive with forwarded headers the proxy setting did not take.

## The house on the same server

The house (`HOUSE_APP` in `deploy/app.conf`) says who signs in to Ratio; Ratio needs no setup and no password of its own then. Set up
the house first, start both once. The setting `Auth__SignInAtHouse` in
`/etc/ratio/ratio.env` (default off) decides whether the pairing hands the sign-in over; with it on Ratio takes no password of its own and
stays closed until it is paired.
As root, once both have a release (after an upgrade from a release without the house, run setup again first: it installs the command):

```
ratio-join-house
```

It turns the setting on, restarts Ratio and pairs the two; it prints no code, and running it again goes on where it stopped. An
installation whose owner has a password of their own is refused and nothing changes. A house without an owner is joined all the
same; run the command once more after the house got its owner. From then on the house also keeps the AI providers: Ratio refuses
to add or change them.

`ratio-way-back` takes the sign-in back, also when the house is gone: it turns the setting off, and a new password is chosen through
the setup link.

A restore of Ratio or of the house ends the pairing; run `ratio-join-house` again. An upgrade alone changes nothing: an install with a
password of its own keeps it.

### Connecting Ratio again, marked as Ratio

The house notes which app a connection was made for when the pairing is offered, from the app name in the command. A connection
without that note gets none of the owner's "About me" details, the form of address included. `ratio-join-house` leaves a working connection as
it is and so adds no note. To pair anew, as root, in one line, once the house has a release whose list of apps names Ratio:

```
set -o pipefail; cogiart_home-owner --pair-offer "Ratio" --return-origin https://<host of Ratio> | ratio-owner --link-to-house
```

The name is the one Ratio gives itself to the house, `Ratio` in this release: the house refuses the code under another name. It also
offers none while it holds a connection of another name, or of none, for the same address: disconnect that one at the house first. The earlier link ends and Ratio's sessions from the
house with it. On one PC the library's pairing tool runs both sides:

```
cogiart-pair --name "Ratio" --return-origin http://127.0.0.1:5100 --house <the house's program> --app <Ratio's program>
```

Against an installed Windows service both programs need the environment of their service (see AGENTS.md, the owner command line).
Pairing Ratio anew has been carried out on a server installation. The command for one PC above is read from the code and the
library's README.

### "About me" and a rollback

A release from before the call line `NeedsAsk` cannot read a run that holds one: after a rollback that run is missing from its
conversation, and the rest of that conversation counts as holding foreign content. The rows stay in the database until they expire,
and the newer release shows the run again. What a rollback of the house does with the details stored there is said in the house's
own server notes.

### The record of actions and a rollback

The release before the record of actions does not know it: a conversation deleted there leaves its rows in the record until they
expire (400 days from the run's start) or the owner deletes the record, which needs the newer release again.

### How long conversations are kept, and a rollback

The owner sets the time at the house (5, 30, 92, 180 or 365 days); Ratio takes it over from there. **Going back to an older release
deletes conversations again that are older than what that release knows:** older than 92 days for a release with the fixed 92, older
than 5 days for one with the fixed 5, at its start or its next daily run. Take a backup first if the longer time was in use.

### Taking an upgrade back together with its database

`ratio-install-release --rollback` switches the program and leaves the database. When the older release does not start with the newer
database, the newer one keeps running. To go back anyway, the database of before the upgrade has to come back with the program. The
server scripts have no command for this; it is done by hand, as root.

**Check first.** While Ratio signs in at the house, this works only for a release that lists `way-back` in the `RELEASE_COMMANDS` of its own
`deploy/app.conf`. An older one is refused, but only at the last command, when the database has already been exchanged and Ratio stands
still. The release `--rollback` leads to has to print a line here; when nothing comes, do not go on:

```sh
grep -E '^RELEASE_COMMANDS=(.* )?way-back( |$)' "$(cat /opt/ratio/previous)/deploy/app.conf"
```

CI plays these commands with Dictor, not with Ratio (the delivery rehearsal of the house). Ratio's database uses the extension `vector`, so it also
needs the extra steps marked `DB_EXTENSIONS=vector` in the server scripts' README ("Going back").

```sh
ls -l /var/backups/kc/ratio/ratio-pre-deploy-*.dump.age   # take the one written by the upgrade that is undone
dump=/var/backups/kc/ratio/<that file>
key=<the private backup key, brought back from where you keep it>
umask 077
age --decrypt --identity "$key" --output /root/before.dump "$dump"
systemctl stop ratio
cd /
runuser -u postgres -- createdb -O ratio -T template0 -E UTF8 ratio_recover
runuser -u postgres -- psql -v ON_ERROR_STOP=1 -c "REVOKE CONNECT ON DATABASE ratio_recover FROM PUBLIC"
runuser -u ratio -- pg_restore -h /var/run/postgresql --no-owner --no-privileges --exit-on-error --dbname=ratio_recover < /root/before.dump
runuser -u postgres -- psql -v ON_ERROR_STOP=1 -c "BEGIN; ALTER DATABASE ratio RENAME TO ratio_newer; ALTER DATABASE ratio_recover RENAME TO ratio; COMMIT;"
shred -u /root/before.dump
ratio-install-release --rollback
```

Delete the key file again. The database that was in use stays as `ratio_newer`; drop it when it is no longer needed, and before the
next time, because the name has to be free. Files in the data folder are not taken back. What happened since the upgrade is gone,
a link to the house made since then included: nobody signs in to Ratio until it is joined again.

Forward again: `ratio-install-release --rollback` once more, then `ratio-join-house`.

## Calling Dictor on the same server

CI installs both on one machine (`deploy/test/together.sh`): Ratio reaches Dictor over https, lists its tools and has it write a
draft, with a stand-in of fixed answers in place of a model. No real model is part of it.

Both apps are installed and have started once. Then, as root:

```
ratio-connect dictor                 # asks once, yes or no
ratio-connect dictor --answer yes    # for an installer without a terminal
```

After a yes it opens Dictor's `/mcp` for programs of this server, names Dictor's host to Ratio, and stores a token of Dictor in Ratio
without showing it. After the yes Ratio reads the drafts it started without asking (`get_writing_result`, `list_drafts`, `get_draft`)
and waits for a running job by itself; `create_draft` and `revise_draft` ask every time. What Ratio reads goes to the language model chosen
in Ratio. Once a run holds foreign text, `list_drafts` and `get_draft` ask again, because Dictor passes texts on. The owner may set each
tool to "ask" in the settings; nothing sets it back. A connection made before this rule keeps asking until the owner changes it. A timer looks once a day
whether the token is due and renews it. A no is kept, and so is a connection the owner deleted: only `ratio-connect dictor --again`, and
a new yes, connects after that. After `ratio-restore` or `dictor-restore` the connection has ended and has to be made anew the same way.
Details: "Connections between apps" in the README of the scripts. A connection the owner made by hand in the settings is left alone.

## Calling Auditus on the same server

`ratio-connect auditus` works the same way: after one yes the eleven reading tools of Auditus run without asking. Auditus
masks the names and addresses it recognizes; names in the text of a note or in a subject can stay readable and go to the provider of the
language model chosen in Ratio. The connection counts as passing nothing on. Auditus brings server scripts of its own, so first do the steps
under "Connecting Ratio with one command" in `docs/deployment.md` of Auditus (its site, its `auditus-owner`, two lines in
`/etc/auditus/frame.conf`), and run Ratio's `setup.sh` again after the upgrade to the release that names Auditus. A connection to Auditus the owner
made by hand is left alone; delete it in the settings first. After `ratio-restore` the connection has to be made anew
with `ratio-connect auditus --again`. After `auditus-restore` too, and there external AI tools are off as well: the owner first switches them on in
the settings of Auditus. Way back: `ratio-connect auditus --answer no`, before a rollback of either app.

On such a connection the setup made, Auditus gives beside each answer the names behind the `NAME` placeholders in it. Ratio shows
them to the owner in place of the placeholders and keeps them with the conversation, so server backups contain them until the
backups are deleted; they never go to a language model, to another app or into a log.

## Reading the weather in Visus on the same server

`ratio-connect visus` works the same way: after one yes Ratio reads the forecast for the place chosen in Visus (`get_weather`) without
asking. The tool takes no input, so nothing of a conversation reaches Visus, and it runs without a click also after foreign text. The name
of the place and the forecast go to the provider of the language model chosen in Ratio and stay in the conversation until it is deleted.
The search is asked for each time (see below).

The same yes covers the official severe-weather warnings for that place (`get_warnings`, no input): Ratio shows the official text itself,
and none of it goes to the provider of the language model. A connection made before the release that names this tool
has not accepted it. When its token already has the scope `search`, one command is enough after both apps are upgraded, and the token
stays valid: `ratio-owner --app-connection tools visus`. Ratio then asks before each reading of the warnings until the owner sets the tool
to allowed on Ratio's page "Connected apps". An old connection with the scope `ask` needs the three commands of the search (next section).
Way back to an older release: it does not show
runs that hold a line of warnings; the data stays.

The connection counts as passing things on, so any tool with input a later Visus brings would ask again after foreign text.

First install the release of Visus that has the tool, let it start once and choose the place there on the overview; then the release of
Ratio that names Visus, then run Ratio's `setup.sh` again. Way back: `ratio-connect visus --answer no`, before a rollback of either app.

## Searching the internet with Visus on the same server

`ratio-connect visus` also accepts Visus' search (`search_web`) and sets it to "ask": every search shows its exact words on a card and
runs only after the owner's click. A yes in the chat never starts it. Ratio offers the search only while Visus lists it for this
connection; without the right for it, the weather still works and the setup reports that a tool is open.

A connection made before this release has not accepted the search yet, and its token has the right for the weather only. After the upgrade
of both apps, make it anew on the server, as root, in three steps:

```
ratio-connect visus --answer no
ratio-connect visus --again
ratio-owner --app-connection tools visus
```

1. The first step ends the old connection and its token.
2. The second step asks for a new yes and stores a new token with the right to search. **Here it normally ends with exit code 4 and "The
   connection is not ready"**: the line before names `search_web` and `get_warnings` as tools that stay off, because a new yes alone accepts no further
   tool of a connection that was there before. Repeating this step does not help; go on with the third. When the lines before give another
   reason (Visus does not answer, the connection is switched off), solve that first.
3. The third step accepts the search and the warnings and sets both to "ask". It ends with exit code 4 when Visus
   does not offer the search or the warnings, and when it names `get_weather`: a tool whose description Visus changed since it was
   accepted stays off until the owner accepts it on Ratio's page "Connected apps". An unchanged weather stays allowed without asking.

Do not put the change off: the new Visus does not renew the token of an old connection any more. Without these steps the weather ends too,
when that token runs out.

Way back to an older release: it does not
show runs that hold a line of a search; the data stays.

## What Ratio brings

`deploy/app.conf` (name, program, limits) and `deploy/ratio.env.example` (the settings). `deploy/build-release.sh <out>` builds
`ratio-<version>.tar.gz` with `api/`, `deploy/` and in `deploy/server` the scripts of the pinned CogiArt.Common commit, and prints
the archive's SHA-256.

## Install

1. Build on a build machine: `deploy/build-release.sh <out>`; note the SHA-256 it prints (`RELEASE_SHA256=`).
2. Copy the archive into a folder only root can write to and check it **before** anything is unpacked, because `setup.sh` runs as
   root out of the archive: `echo "<sha256>  <archive>" | sha256sum --check`, with the sum of the build run, not the one out of the
   `.sha256` file beside the archive. Only then unpack its `deploy/` folder to a folder under `/root`.
3. The server needs `aspnetcore-runtime-10.0` and a current Caddy; setup installs what is missing from the configured package
   sources, so add the Microsoft or Caddy source first where the distribution lacks them. Start PostgreSQL if it is installed.
4. As root: `deploy/server/setup.sh deploy/app.conf <public-host> --check`, then without `--check`.
5. Check `/etc/ratio/ratio.env`. Keep a copy of `/etc/ratio/keyring-certificate.pfx`, its password and the backup key
   `/root/ratio-backup-identity.txt` outside the server, then remove the key from the server.
   Set the time zone there too, for example `TZ=Europe/Zurich`: the weekly reading (off until the owner turns it on) starts at
   night by the clock of the service, and the daily search for promises (also off until turned on) runs between seven and twelve
   by the same clock. Without the line the service runs in the server's zone, mostly UTC, and that night window
   lies one to two hours later by Swiss time (from 01:00 in winter, from 02:00 in summer). The daily count of model calls in the AI
   settings takes its day from the same zone. An existing `ratio.env` is never
   rewritten: add the line by hand and restart the service.
6. `ratio-install-release <archive> <sha256>`, then put your address into `/etc/caddy/ratio-allowlist.caddy` and reload Caddy.
7. `ratio-join-house` (above). Only an install without a house has a setup of its own: `ratio-owner --setup-link` shows its link.

Upgrade: `ratio-install-release` with the next archive and the sum of its build run. Before anything is switched it asks
the new release whether it opens the key ring and the stored secrets (`--check-key-ring`). It installs the app only. Back:
`ratio-install-release --rollback`. Backup and restore: `ratio-backup`, `ratio-restore <dump> --identity <key> --files`.

**After an upgrade run setup once more** when `deploy/app.conf` or `deploy/server` changed (a new release says so at the end of its
installation, once the installed script is new enough; on a server set up before that, run it anyway):
`bash /opt/ratio/current/deploy/server/setup.sh /opt/ratio/current/deploy/app.conf <public-host>`. The proxy site, the unit and the
role's connection limit come from there. An existing `ratio.env` is never rewritten: add `Maximum Pool Size=30` to its connection
string by hand.

## Meaning search (pgvector)

`deploy/app.conf` names the extension `vector` and the package `postgresql-19-pgvector`: setup installs the package from the
configured package sources and creates the extension as database administrator; Ratio never does. Before the first setup with it,
look at what the package brings: `apt-get -s install --no-install-recommends postgresql-19-pgvector`. If that also upgrades
`postgresql-19`, PostgreSQL restarts and every app of the server loses its database connections for that moment.

Then run setup from the new release's `deploy/` folder and install the release (or restart Ratio). Going back to a release without the
extension in its `app.conf` keeps the extension, and backups go on as long as setup is not run from that older release.

### The embedding model

The model (`ibm-granite/granite-embedding-97m-multilingual-r2`, Apache-2.0, about 415 MB) does not come with a release and Ratio
never downloads it. It is fetched once, as root, into a read-only folder beside the app and stays there across releases.

**New installation** (its `/etc/ratio/ratio.env` is written from the current example and its unit has the higher memory limit): once a
release is installed, fetch the model and restart.

```
bash /opt/ratio/current/deploy/fetch-embedding-model.sh /opt/ratio/models/granite-embedding-97m-multilingual-r2
systemctl restart ratio
```

**Existing installation**, after the upgrade to a release that knows the model, in this order and without restarting Ratio in between:

1. Fetch the model, as root:
   `bash /opt/ratio/current/deploy/fetch-embedding-model.sh /opt/ratio/models/granite-embedding-97m-multilingual-r2`
2. Add to `/etc/ratio/ratio.env` (an existing file is never rewritten):
   `Memory__Embedding__ModelDirectory=/opt/ratio/models/granite-embedding-97m-multilingual-r2` and `ORT_DISABLE_TELEMETRY=1`
3. Run setup of the new release once more. It raises the unit's memory limit if the upgrade did not already (the setup after an
   upgrade, above, does):
   `bash /opt/ratio/current/deploy/server/setup.sh /opt/ratio/current/deploy/app.conf <public-host>`
4. Check the limit: `systemctl show ratio -p MemoryMax` answers `MemoryMax=1610612736` (1536M).
5. `systemctl restart ratio`

**When the model does not fit into the unit's limit, the kernel kills the whole service**, not only the meaning search: Ratio does
not fall back to keywords. Observed in the CI rehearsal with a limit of 768M and no swap: the kernel killed Ratio while the
background job loaded the model (`status=9/KILL`), systemd started it again, the next load was killed too, the proxy answered 502
and no vector was computed. At the old limit of 1G that load survived in the same rehearsal, with and without swap (peak about
0.8 GB; only the background job with five short entries, no question under that limit). These are runs on a CI runner and no
promise that 1G is enough.

The script (needs `curl`) takes the files at a pinned revision, keeps them only with the pinned SHA-256 and puts the licence text
beside them. While the line or the files are missing, or a sum is wrong, or the model does not load, memories are found by keywords
only and Ratio's log says why. The folder is in no backup: fetch it again on a new server. The model is loaded at first use and
released after ten idle minutes. In the CI rehearsal (`deploy/test/model.sh`: installed Ratio under systemd, 500 entries, one
run on 2026-12-28, a runner and no real server) the unit took about 0.1 GB before the first load, 0.75 to 0.86 GB with the model
loaded, about 0.4 GB after the idle release and 1.1 GB at most after the model was loaded again. The test process of the CI tests,
which holds other things too, took about 0.7 to 1.1 GB with the model loaded and 0.25 to 0.5 GB after release (several runs). The
unit's limit is `MEMORY_MAX=1536M`.

In the same run both searches of a follow-up question took 24 ms together (median of five). The first question after the idle
release took 1.06 s for both, 1.03 s of it for loading the model; the limit is 2 s. A server that has to read the model file from a
slow disk first may pass it: that one question is then answered with keywords only, while the load goes on for the next one.

**Telemetry of ONNX Runtime**, the library that runs the model (package 1.31.0): its Linux libraries read `ORT_DISABLE_TELEMETRY`, which
switches the telemetry off as ONNX Runtime documents it; `ratio.env` sets it and Ratio sets it again in its process before the
runtime starts. Its Windows libraries do not contain that name and import the Windows event tracing functions: on Windows the
variable does nothing, and the runtime writes events (hardware facts such as CPU model, core count and memory; no text of the
owner) to Windows event tracing under the Microsoft telemetry option. Whether Windows uploads them is not proven. Switching the
model on for Windows PCs is a decision of the owner that has not been taken.

## Owner commands

`ratio-owner <arguments>` runs Ratio's own command line with the settings and the user of the service. `--setup-link` shows the link
of the first setup; `--reset-owner` tells whether an owner exists, `--reset-owner --confirm` removes the owner's sign-in (stop the
service before, start it afterwards).

## Before the server is reachable

- A security review of the server mode, the unit and the proxy.
- The embedding model has run on the real server since 2026-12-29 (loaded and tried with one invented entry). Still open for it:
  its memory over days and its time under real use.
- Not verified: a real certificate, the conversation and the language model, speech (no local speech service is set
  up), upgrade and rollback with a new database migration, real memory use, a connection from Ratio to another app on the server.
