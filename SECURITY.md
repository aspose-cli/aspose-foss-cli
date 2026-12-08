# Security policy

Report a vulnerability privately, through the private vulnerability reporting of the site that hosts
this repository, never in a public issue. Name the commit, the operating system and the engine
version (`aspose-foss schema` prints it), and attach a small made-up document that shows the problem.
Send no real documents, passwords or certificates.

## Boundaries

After each boundary come the tests that check it: a project under `tests/`, without its prefix
`Aspose.Foss.Cli.`, and a class or method in it.

- **What is read.** The files named on the command line and in the operations (`--ops`), and the
  system's fonts. A file that a document refers to is not opened. That is why `pdf convert` takes no
  HTML, Markdown or SVG: the engine's importers follow the paths in them. Operations can name any
  PDF or picture you can read, so trust them only as far as whoever wrote them.
  Tests: `Pdf.Tests/CanaryTests`, `Slides.Tests/CanaryTests` and `Cells.Tests/CanaryTests` run every
  command that opens a document on one that refers to a web address, local files and, on Windows, a
  network path; `Tests/CanaryTests` shows that they would notice an access.
- **Network.** No request a document causes leaves the process. Before any engine code runs, the
  default proxy of .NET's `HttpClient` and `WebRequest`, the only ways the engines use, becomes one
  that refuses every connection; a successful result names what was refused (`NETWORK_BLOCKED`). It
  is not a firewall: it would not stop code that opens a socket itself. An address given as an input
  is refused; a network path given as one is read like any file.
  Tests: `Host.Tests/ProcessTests`, `Host.Tests/InputTests`, and the canary tests above.
- **What is written.** A command writes into a new directory `.aspose-foss-*` beside the target, and
  one rename puts the finished file or directory in place. When it fails, that directory is removed
  and the target is as it was. Without `--overwrite` nothing is replaced, not even a target that
  another process creates meanwhile; an output directory is never replaced.
  Tests: `Host.Tests/OutputTests`. The weaker cases, tested only where a test is named:
  - On a Linux file system without a rename that refuses to replace (Windows drives under WSL), a
    file is published by a hard link, which is as strict; without hard links either, the command is
    refused unless `--overwrite` is given. An output directory is first made empty and then replaced
    by the finished one: runs of the CLI do not overwrite each other, but another process that swaps
    it in between is not noticed, and a run killed in between leaves it empty.
  - A run that is killed can leave its `.aspose-foss-*` directory, with document content in it. When
    another process holds that directory open, the command reports `INTERNAL_ERROR` even if the
    output is already in place.
  - `skill install --overwrite` replaces its files one by one; after a failure those already replaced
    stay (`Host.Tests/SkillInstallTests`).
- **Names of written files** never come from a document, only the extension of an extracted PDF
  attachment does, when it is 1 to 10 ASCII letters and digits. It can be `.exe`.
  Tests: `Pdf.Tests/ExtractTests.Attachments_writes_each_files_bytes_under_a_name_of_the_clis_own`.
- **Passwords** are given by the name of an environment variable, and the CLI writes none into a
  result or an error. A name that is not set does appear in the error: never give the password itself.
  Tests: `Host.Tests/CommandLineTests.A_secret_is_read_from_the_named_variable_and_never_shown`,
  `Core.Tests/BindTests.A_password_change_reaches_the_command_and_stays_out_of_the_report`.

## What is not promised

- **Deleting is not erasing.** The text of a deleted annotation or bookmark stays in the PDF's bytes;
  the picture of a deleted picture frame stays in the presentation, and `slides extract` still writes
  it. To remove what a PDF page shows, use `redact_area`; a document with a form is refused until
  `flatten_form` has run. It clears the rectangle on that page, not a copy of the same text in a
  bookmark, the title or an attachment. Tests, for text, form values and annotations, not for images
  and drawings: `Pdf.Tests/RedactTests`.
- **`pdf split` does not remove content.** A part can still hold images of pages it does not show.
- **Encryption is not kept everywhere.** `pdf edit`, `sign`, `split` and `convert --to pdf` keep it.
  Rendered pages, extracted files and other conversions of an encrypted PDF are not encrypted, nor are
  its pages once inserted into an unencrypted document.
  Tests: `Pdf.Tests/ConvertTests.Only_pdf_keeps_the_password_of_an_encrypted_input`.
- **Signatures do not survive a rewrite.** `pdf edit` invalidates them and warns with
  `SIGNATURES_INVALIDATED`; `merge`, `split` and `convert` invalidate or drop them without a warning.
  `sign` keeps the earlier ones. `valid` means that the signed bytes are intact, not that the signer
  is trusted or the certificate not revoked. Tests: `Pdf.Tests/SignTests`.
- **There is no sandbox.** The engines parse untrusted files in this process, with your rights.
- **There is one resource limit.** An input over 512 MB is refused (`Host.Tests/InputTests`). Time,
  memory, output and the operations document have no limit, and a small file can use a lot of them.
  Run untrusted documents under limits of the operating system or in a container.
