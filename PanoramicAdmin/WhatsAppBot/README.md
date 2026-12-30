# Panoramic FT WhatsApp Bot

The bot replies to `!KPCS Auto CN FT` with a PNG summary for the requested district.
It calls the protected PanoramicAdmin endpoint and renders the summary in a
headless page using the WhatsApp Web browser.

## Configure PanoramicAdmin

Set the same long random API key in PanoramicAdmin and the bot. For local
development, configure `WhatsAppBot__ApiKey` in
`PanoramicAdmin/.env` (see the PanoramicAdmin README). In the bot's `.env`, set
`PANORAMIC_API_TOKEN` to that same value.

For other hosting environments, configure `WhatsAppBot__ApiKey` in the
PanoramicAdmin process environment.

The API endpoint is:

```text
GET /api/whatsapp/ft-summary/{district}?days=7
Header: X-Bot-Api-Key: <same secret>
```

## Start the bot

Use Node.js 18 or newer. From this directory, copy the template and edit `.env`
with the PanoramicAdmin URL, matching API key, approved WhatsApp sender/group
IDs, and any optional n8n settings:

```powershell
Copy-Item .env.example .env
notepad .env
npm install
npm start
```

The bot loads `.env` from this directory on startup. Keep real credentials in
`.env`; it is ignored by Git. Do not commit or share it. Values set in the
process environment take precedence over values in `.env`. The `.env.example`
file contains placeholders only and can be copied again to restore the template.

Set `PUPPETEER_EXECUTABLE_PATH` if Puppeteer's Chromium download is unavailable
and Chrome is already installed on the bot host. Otherwise Puppeteer downloads
its managed browser during `npm install`.

The sender allowlist accepts phone numbers (country code, digits only), WhatsApp
IDs such as `6281234567890@c.us`, or group IDs. In a group, allow the sender's
phone ID to restrict the command to specific users, or allow the group ID to
allow every group member to use it. The bot ignores commands from senders not
on this allowlist.

Scan the QR code printed in the terminal with the WhatsApp account used by the
bot. The `LocalAuth` session is stored in `.wwebjs_auth`; keep that directory
persistent on the bot host and never share it. The bot responds in the same
chat where the command was sent.

## Code layout

- `index.js` loads configuration and starts the bot.
- `src/config.js` reads and validates environment variables.
- `src/whatsapp-bot.js` handles WhatsApp events and dispatches commands.
- `src/wa-bot-autocn-kpcs.js` handles the `!KPCS Auto CN FT` command.
- `src/wa-bot-autocn-brcb.js` handles the `!BRCB Auto CN` and `!BRCB Auto CN FT` commands.
- `src/wa-bot-scrum-smare.js` handles the `!tugas saya` command for Smart Refueling.
- `src/wa-bot-mom.js` handles MoM commands using Project Issue data and active Master Bot rules.
- `src/wa-bot-mom-wdi.js` handles WDI MoM requests for the current Jakarta week.
- `src/whatsapp-send-bridge.js` sends authenticated, in-app WhatsApp messages through the connected bot account.
- `src/n8n-webhook.js` calls n8n and parses its reply.
- `src/panoramic-api.js` requests Fuel Truck summary data.
- `src/summary-image.js` renders the PNG and WhatsApp caption.

## Command

```text
!KPCS Auto CN FT
!BRCB Auto CN
!BRCB Auto CN FT
```

Enable each command's district in `WHATSAPP_ALLOWED_DISTRICTS`, separated by
commas (for example, `KPCS,BRCB`).

Send `!id` from a WhatsApp group to have the bot reply with that group's ID.
Use that ID as `WHATSAPP_ALLOWED_SENDERS` to allow every member of that group
to request summaries.

## Smart Refueling Scrum tasks

The command `!tugas saya` returns the sender's tasks across all SMARE PBI
sprints, limited to `Belum dimulai` and `Sedang dikerjakan`. A PBI sprint is
included only when it has at least one matching task. The command is only
enabled in the group IDs listed in `WHATSAPP_SMARE_TASK_GROUP_IDS` (comma-separated).
Send `!id` in the intended group to obtain its ID, then set the variable in the
bot `.env`.

Run `Database/Scripts/Create_MasterPic.sql` against `db_panoramic` before
starting the feature. Add each PIC's WhatsApp number to Master PIC in
international format (for example `+6281234567890`). The bot asks
`whatsapp-web.js` to map a sender's WhatsApp LID to its phone number when
possible. The optional WA ID field is a fallback for accounts whose phone
number cannot be resolved; store the sender ID exactly as shown in WhatsApp,
such as `6281234567890@lid`.

Project Issue's **Kirim WA** button sends the Action Plan directly from the
connected bot account; it does not open a WhatsApp chat. Keep the bot running
and connected. The local send bridge listens on `127.0.0.1` using
`WHATSAPP_BOT_BRIDGE_PORT` (default `3100`) and authenticates with the same
`WhatsAppBot__ApiKey` / `PANORAMIC_API_TOKEN` value. PanoramicAdmin uses
`http://127.0.0.1:3100` by default; override it with
`WhatsAppBot__BridgeUrl` if needed. The bridge is loopback-only by design and
should not be exposed directly to the network.

## n8n command

The configured group can send `@omp manual`. Set the n8n production webhook
URL before starting the bot. `N8N_ALLOWED_GROUP_ID` accepts one or more
comma-separated group IDs:

```bash
export N8N_WEBHOOK_URL='https://your-n8n-host/webhook/whatsapp-omp-manual'
export N8N_WEBHOOK_TOKEN='same-secret-as-the-n8n-header-auth-credential'
export N8N_ALLOWED_GROUP_ID='120363425559351535@g.us,120363412809510667@g.us'
```

In n8n, configure the Webhook node for `POST`, connect it to the processing
nodes, and finish with a Respond to Webhook node. Set the Webhook response mode
to use that response node. The bot sends JSON containing `command`, `text`,
`chatId`, `senderId`, and `receivedAt`. The response should be JSON with a
`message`, `text`, or `reply` string, for example:

```json
{ "message": "Hasil proses data manual..." }
```

If Header Auth is enabled on the Webhook node, use header name
`X-N8N-Webhook-Token` and configure the same value in `N8N_WEBHOOK_TOKEN`.
The result is sent back to the same group. Responses longer than 3,500
characters are truncated, so use a Code or Set node to return a concise
summary rather than all query rows.

## Status servis (`!servis`)

```text
!servis smms            (sama dengan today)
!servis smms today
!servis smms besok
!servis smms kemarin
!servis smms detail     (teks lengkap; bisa digabung: !servis smms besok detail)
```

Balasan bawaan berupa **gambar tabel** (`src/status-servis-image.js`, dirender
lewat browser WhatsApp Web seperti Resume FT) dengan caption ringkas: jumlah unit
per status dan daftar unit "Belum dicuci". Status unit: **Selesai** (ada RFU OUT),
**Di bay** (sudah WS IN), **Washing** (baru Washing/Tyre), **Belum mulai**.
Kata `detail`, data kosong, atau gagal membuat gambar menghasilkan teks lengkap.

Bot mengurai perintah, menghitung tanggal menurut kalender `Asia/Jakarta`, lalu
mengirim `{ command, district, day, date, chatId, senderId, receivedAt }` ke
n8n. n8n menjalankan query ke `db_bigdata_plan` dan mengembalikan JSON
`{ district, date, units: [...] }`; bot yang memformat balasan WhatsApp dan
membaginya bila lebih dari 3.500 karakter.

Data yang ditampilkan per unit:

- `tbl_t_plant_predictive_maintenance`: `equip_no`, `plan_start_time` (jam plan),
  `estimated_lead_time`, `estimade_rfu`, `update_estimated_rfu_1..3` (yang
  ditampilkan adalah update terbaru, estimasi awal ikut ditampilkan bila berbeda).
- `rfid.tbl_t_rfid_input` (`district` = `dstrct_code`, `unit_number` = `equip_no`):
  tahapan servis dari pembacaan RFID pada hari servis (00:00-23:59 pada
  `plan_start_date`), selalu memakai **pembacaan pertama**:
  1. **Washing**: `location_bays` = `Washing`. Bila belum terbaca tetapi unit
     sudah terbaca di tahap berikutnya, ditampilkan `Belum Dicuci!`.
  1a. **Tyre IN** (opsional): `location_bays` diawali `Tyre`. Barisnya hanya
     muncul bila unit pernah terbaca di Tyre.
  2. **WS IN**: salah satu dari `BAYS 1/2/7/8 DALAM/LUAR`. Jamnya adalah
     pembacaan pertama di bay mana pun (unit harus melewati bay Luar sebelum
     Dalam). Tulisan bay adalah bay Dalam bila unit pernah terbaca di Dalam;
     bila hanya di Luar, yang ditulis bay Luar.
  3. **RFU IN**: `location_bays` = `RFU IN`.
  4. **RFU OUT**: `location_bays` = `RFU OUT`.
  RFU IN dan RFU OUT hanya dihitung bila terbaca pada atau setelah jam WS IN;
  pembacaan sebelum WS IN (misalnya dari servis sebelumnya) diabaikan, dan
  bila unit belum punya WS IN, keduanya dikosongkan.
  Tahapan yang belum terbaca ditampilkan `–`. Baris terakhir menampilkan posisi
  RFID terbaru unit hari itu.

Hanya baris dengan `equip_class = 'DT'` dan `submit_code` bernilai 2 atau lebih
(`>= 2`) yang ditampilkan.

Pengaturan:

1. Di n8n pilih **Import from File** dan impor `n8n/status-servis.workflow.json`.
2. Buat kredensial **Microsoft SQL** ke `db_bigdata_plan` memakai pengguna
   **baca-saja** (hak `SELECT` hanya pada dua tabel di atas), lalu pilih
   kredensial itu di node *Query Status Servis*.
3. Pilih kredensial **Header Auth** (`X-N8N-Webhook-Token`, nilai sama dengan
   `N8N_WEBHOOK_TOKEN`) di node *Webhook*, lalu **aktifkan** workflow.
4. Di `.env` bot isi `N8N_STATUS_SERVIS_WEBHOOK_URL` (URL *Production*) dan
   `N8N_STATUS_SERVIS_GROUP_IDS` (ID grup dari perintah `!id`, pisahkan dengan
   koma), lalu restart bot.

Catatan:

- Nama kolom `estimade_rfu` ditulis persis seperti yang diberikan. Jika SQL
  Server menjawab `Invalid column name`, ganti menjadi `estimated_rfu` pada
  query di n8n.
- Skema tabel: `dbo.tbl_t_plant_predictive_maintenance` dan
  `rfid.tbl_t_rfid_input`. Sesuaikan bila skemanya berubah.
- Node Microsoft SQL menyisipkan nilai ke teks query, sehingga node *Validate*
  hanya meloloskan `district` (huruf/angka/`_`/`-`, 2-10 karakter) dan `date`
  (`YYYY-MM-DD`). Jangan menyisipkan teks bebas dari pesan WhatsApp ke query.
- Untuk tabel RFID yang besar, indeks pada `(district, unit_number,
  rfid_timestamp DESC)` mempercepat pencarian posisi terakhir.

## Trace RFID unit (`!<district> <unit>`)

```text
!smms dt5076
```

Menampilkan urutan lokasi RFID satu unit pada **kemarin dan hari ini** (kalender
`Asia/Jakarta`), karena servis bisa berlangsung lintas hari. Jam hari ini tampil
`HH:mm`, kemarin `dd/MM HH:mm`.
Karena satu lokasi bisa terbaca berkali-kali, hanya **pembacaan pertama tiap
kunjungan** yang ditampilkan: pembacaan beruntun di lokasi yang sama dilipat
jadi satu. Bila unit pindah lalu kembali ke lokasi sebelumnya, kembalinya
dihitung kunjungan baru dan ditampilkan lagi. Contoh balasan:

```text
28/12 22:10 · WASHING
28/12 23:00 · BAYS 1 LUAR
06:10 · WASHING
07:00 · BAYS 1 LUAR
```

Nomor unit harus berisi huruf lalu angka (mis. `dt5076`), sehingga perintah
lain seperti `!mom p5m` atau `!KPCS Auto CN FT` tidak terpengaruh.

Pengaturan: impor `n8n/rfid-trace.workflow.json` ke n8n (kredensial SQL
baca-saja dan Header Auth sama seperti `!servis`), aktifkan, lalu isi
`N8N_RFID_TRACE_WEBHOOK_URL` di `.env` bot. Grup yang diizinkan memakai
`N8N_RFID_TRACE_GROUP_IDS`; bila kosong, mengikuti `N8N_STATUS_SERVIS_GROUP_IDS`.
Query membaca `rfid.tbl_t_rfid_input` (`district`, `unit_number`,
`rfid_timestamp`, `location_bays`) dan melipat pembacaan beruntun dengan `LAG`.

## Project Issue MoM

Run `Database/Scripts/Create_MasterBot.sql` against `db_panoramic` to create
the Master Bot table and seed the initial MoM rule. Use the **Master Bot** menu
under **ADMINISTRATOR** to edit the bot's trigger words, Project/Status filter,
and active status. Separate trigger words with commas; every configured word
must appear as a standalone word or phrase after the `@pano` prefix. Rule
changes are read for each message and do not require restarting the bot.

For example, the initial rule matches `@pano apa MoM P5M kemarin?` and returns
Project Issue entries dated yesterday whose Project name or Project Status
contains `P5M` (case-insensitive). The legacy command `!mom p5m kemarin` also
continues to work. The bot includes the Strategic Action, Action Plans, status,
issuer, PICs, and feedback. It queries the protected PanoramicAdmin endpoint
directly, so it does not require an n8n workflow. "Yesterday" uses the
`Asia/Jakarta` calendar date.

For WDI MoM entries from the current week, add an active **MoM** rule in Master
Bot with trigger words `mom,wdi,minggu,ini` and filter value `WDI`. Send
`@pano mom wdi minggu ini apa?`. The WDI handler queries Monday through Sunday
in the `Asia/Jakarta` timezone and leaves the existing MoM handler unchanged.

`whatsapp-web.js` automates WhatsApp Web and is not the official WhatsApp
Business API. Keep the bot on a trusted host and account for possible WhatsApp
Web changes or account restrictions.
