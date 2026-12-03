# Knowledge files in chat

A file attached in the composer is turned into Markdown (or plaintext) when the message is
sent and saved as a **knowledge file** in the chat. The model reads it with
the knowledge file tools.

## Flow

1. **Upload.** A file picked in the composer is streamed to a temp file. Size,
   SHA-256 and image signature are checked on the way. A refused file shows
   its reason on its chip. The same content picked twice in one composer is
   refused. (`Services/Attachments`)
2. **Send.** The turn takes the composer's ready attachments at once and owns
   their files until it ends, on every path. The message lists them as
   processing from send, so a turn that ends early shows them as interrupted.
   A file that finishes uploading after send stays for the next message.
   (`SentAttachments`)
3. **Already saved?** An attachment with the same content as a file already in
   the chat is available as that file, with the same `fileId`, and is not
   processed again. (`TurnAttachmentProcessor`)
4. **Pipeline.** The other attachments are processed one at a time, in the
   order they were attached. The knowledge-file pipeline turns each into a
   new knowledge file: it converts the file to Markdown, checks its size,
   builds the outline and adds a summary. Conversions run off the circuit,
   each with a timeout, in two pools shared by all users: local conversions at
   most one per CPU core, and remote ones, which wait on a provider such as
   the image model, in a pool of their own. The pipeline never saves.
   (`KnowledgeFilePipeline`, `Services/KnowledgeFiles/Conversion`)
5. **Save.** The turn saves each new knowledge file and releases its temp
   file at once, so it stops counting against the user's quota while the
   answer streams. The attachment is then **available** (`fileId`). A file
   that fails in conversion or saving is **unavailable** (with a reason), and
   the turn goes on.
6. **Attachment line.** The user message sent to the model names each file
   with its `fileId`, or its reason if unavailable, and says to read the file
   before answering about it. (`AttachmentLine`)
7. **Reading.** The model reads a file with `read_file`: the whole file when
   it fits in one read, otherwise `get_outline` first to find the part to
   read. A CSV's outline is only fixed blocks of lines, so it is read in
   ranges, and a read that starts after its header line (the first line that
   is not blank or an Excel `sep=` line) also returns that line as
   `csvHeader`, paid for out of the read's token cap. `list_files` shows every file with its
   summary and size. (`AIFunctions/KnowledgeFileTools`)

States of an attachment: Uploading → Ready → *(send)* Processing →
**Available** (`fileId`) or **Unavailable** (reason).

## Rules

- **Processed on send, not on upload.** Until then an attachment is only a
  temp file plus metadata. The turn waits for processing, which is part of
  the turn: opening another chat stops it like the answer, and closing the
  tab stops it when Blazor drops the circuit. Files settled before a stop are
  saved.
- **Markdown is the only stored form.** Originals are never kept. Each file
  records its `ContentOrigin` (`TextFile`, `Pdf`, `Docx`, `Xlsx`, `ImageDescription`), and the tools
  turn it into a note on how far to trust the text.
- **One row per file, written only when the file is ready.** Line count and
  token estimate are computed on save. The outline is computed on every read
  and never stored.
- **A file that fails never fails the turn.** It shows as unavailable, with
  its reason, in both the attachment line and the user's bubble.
- **The attachment line is a snapshot stored on the turn**
  (`ChatTurn.AttachmentsJson`). It replays unchanged even after a file is
  deleted.
- **Tools are bound per turn** to the owner and the chat. They address files
  by `fileId`, read by line numbers, and are capped by tokens, not lines. They
  are added only when the chat has knowledge files.

## Supported formats

- `.md`, `.txt` and `.csv`, used as they are. A `.csv` is not turned into a
  table: the rows are kept as written, except that a line break inside a
  quoted field becomes `↵`, so each record is one line. A file that ends
  inside quotes is kept unchanged. For a question that needs every row, the
  model is told to read the whole CSV in consecutive reads, compute each
  read's part and combine them, and to say that a calculated number can be
  checked in Excel.
- `.pdf` and `.docx`, as their extracted text.
- `.xlsx`, each visible sheet as a `##` heading with the sheet's name,
  followed by its blocks: a sheet is split into separate tables wherever a
  whole row or column between them is empty, and a range formatted as an
  Excel table is its own table under a `###` heading with its name. A block's
  header is its first row; a lone cell, such as a title, is a paragraph.
  Hidden sheets are left out. Values are written as stored (a formula's cached
  result, numbers in invariant form), except cells with a date or time format,
  which are written as ISO dates and times, and checkboxes, written as ☑ and ☐.
  Bold, italic, strikethrough, superscript and subscript are kept, from the
  cell's font and from rich text within a cell, as are links to addresses
  outside the workbook. A cell merged across columns spans them in the table;
  one merged down rows stays in its first row. Underline, colour, fill and
  alignment have no Markdown and are left out, as for `.docx`. A cell with a
  dropdown (a list data validation) gets a footnote reference, and the
  dropdown's options are written once after its sheet, as
  `[^valg1]: Valg i nedtrekkslisten: …`. The options are read from the typed
  list, a range or a defined name, also on a hidden sheet, and cut after 100;
  a list Excel computes, such as `INDIRECT(...)`, adds nothing.
- `.png` and `.jpg`, read by a vision model (`ImageConversionModel`): a
  description followed by the text in the image.
