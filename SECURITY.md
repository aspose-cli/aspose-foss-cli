# Security policy

Report a vulnerability privately, through [private vulnerability reporting](https://github.com/aspose-cli/aspose-foss-cli/security/advisories/new),
never in a public issue. Name the commit, the operating system and the engine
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
  command that opens a document on one that refers to a web address, local files (watched for opens
  on Windows and Linux, and for reads via access time on macOS) and, on Windows, a network path;
  `Tests/CanaryTests` shows that they would notice an access.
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
  - On a Unix file system without a rename that refuses to replace (such as Windows drives under WSL
    or a macOS volume without `RENAME_EXCL`), a file is published by a hard link, which is as strict;
    without hard links either, the command is refused unless `--overwrite` is given. An output
    directory is first made empty and then replaced by the finished one: runs of the CLI do not
    overwrite each other, but another process that swaps it in between is not noticed, and a run
    killed in between leaves it empty.
  - A run that is killed, or one whose `.aspose-foss-*` directory another process holds open, can leave
    that directory behind, with document content in it.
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
  it.
- **Redacting is not erasing.** `redact_area` takes what lies under a rectangle off one page, so that
  the page neither shows it nor gives it to a search (`Pdf.Tests/RedactTests`). The saved file can
  still hold it, and somebody with a PDF tool, or `pdf extract`, can get it out: the engine leaves a
  picture, a flattened field or an annotation in the file while anything else still refers to it, such
  as the resources of another page or the structure of a tagged document. Copies in a bookmark, the
  title or an attachment stay as well. **To erase, render the redacted pages and create a new PDF from
  the pictures**; it holds those pixels and nothing else of the old file. Test: `Pdf.Tests/ErasedFileTests`.
- **`pdf split` does not remove content.** A part can still hold the text, images and drawings of pages it does not show.
- **Encryption is not kept everywhere.** `pdf edit`, `sign`, `split` and `convert --to pdf` keep it.
  Rendered pages, extracted files and other conversions of an encrypted PDF are not encrypted, nor are
  its pages once inserted into an unencrypted document.
  Tests: `Pdf.Tests/ConvertTests.Only_pdf_keeps_the_password_of_an_encrypted_input`.
- **Signatures do not survive a rewrite.** `pdf edit`, `merge`, `split` and `convert --to pdf` write the
  file anew and warn with `SIGNATURES_INVALIDATED`. `sign` keeps the earlier ones. `valid` means that the signed bytes are intact, not that the signer
  is trusted or the certificate not revoked. Tests: `Pdf.Tests/SignTests`.
- **There is no sandbox.** The engines parse untrusted files in this process, with your rights.
- **There is one resource limit.** An input over 512 MB is refused (`Host.Tests/InputTests`). Time,
  memory, output and the operations document have no limit, and a small file can use a lot of them.
  Run untrusted documents under limits of the operating system or in a container.
