---
name: aspose-foss
description: {{description}}
---

# Aspose FOSS CLI

`aspose-foss` is a command you run in a shell. It reads, creates and changes document files on this machine and never uses the network. Every command is `aspose-foss <product> <command>`, and every result is one line of JSON.

{{products}}

**Read the page that matches your file before you run anything on it, and only that page.** It lists the objects of that kind of file, gives examples that work, and says what is not possible. The other pages are about other kinds of file: open one only when the task goes on with a file of that kind. The rules below are the same for every product. Replace each `<…>` in a template, the brackets included.

## First commands

1. `aspose-foss --version` prints a version. When the command is not found, tell the user and stop.
2. Look at the file before you change it: `aspose-foss <product> read <file>`.
3. Write the changes into an ops document (below) and run `create` or `edit`.
4. Check the result the command prints, then tell the user the path of the new file.

## Read and search

```text
aspose-foss <product> read <file> --at <address> --kind <kind> --limit 200
aspose-foss <product> search <file> --pattern "<text>" --at <address>
```

- `read` lists objects in document order. Each has `at` (its address), `kind`, and `props` (its rows, by name). A row without a value is left out.
- `--at` starts at one object and covers everything below it. Without it the whole document is read.
- `--kind` keeps only objects of that kind. Give it several times for several kinds.
- One result is a window that ends after `--limit` entries: 50 when not given, 500 at most. A window can hold more: a search keeps the hits of one object together, and no window ends before an object whose address another object shares. **When the result has `next`, there is more**: run the same command with `--from "<next>"`, until no `next` comes back.
- `search` ignores case unless you give `--match-case`. `--regex` makes the pattern a regular expression. To match text that starts with a dash, join it with `=`: `--pattern=-h`. A hit has `at`, the `row` it is in, and the `text` that matched. A window without hits can still have `next`: go on.
- `search` looks only in the rows the schema marks `searched`. No hit means "not in those rows". The warning `NOT_LISTED` names objects that were not looked at at all: look there with `--at` before you say that something is not in the file.

## Addresses

- An address names one object; a file made elsewhere can hold two at one address, such as two comments on one cell, and a change there is refused with `ADDRESS_AMBIGUOUS`: tell the user. The document itself is a single word, given on the product's page. Everything else is a path from the document down: `<segment>/<key>/<segment>/<key>`.
- Copy addresses from `at` in a result. Do not invent them.
- A key is a name, an id, or a position counted from 1. A position changes when an object before it is added or deleted, so read the file again after you have changed it.
- Put an address that holds a space in double quotes on the command line.
- In a name, `/` is written `\/` and `\` is written `\\`. JSON doubles every backslash: `at` shows `\\/`, which you copy unchanged into an ops document and write as `\/` on the command line.

## The ops document

Save the changes as a JSON file and give its path to `--ops`. It holds at least one operation: to keep a file as it is, copy it with the shell. Do not put the JSON itself on the command line: shells change its quotes. **Save the file as UTF-8**: a file in a code page, such as GBK, is refused with `OPTION_INVALID`. A script must name the encoding, because it otherwise writes the system's code page: in PowerShell 5 `Set-Content <file> -Encoding utf8`, in Python `open(<file>, 'w', encoding='utf-8')`. Each entry has one of five shapes:

```json
{"ops": [
  {"set": "<address>", "props": {"<row>": "<value>"}},
  {"add": "<add>", "in": "<address of the parent>", "args": {"<argument>": "<value>"}, "props": {"<row>": "<value>"}},
  {"delete": "<address>"},
  {"move": "<address>", "to": 0},
  {"do": "<action>", "args": {"<argument>": "<value>"}}
]}
```

- `set` changes the rows you name and no others. `add` creates an object, then sets its `props`; leave out `args` or `props` when there are none. `move` puts an object at a position among its siblings, counted from 0. `do` runs one action.
- Write numbers and booleans as JSON does: `12` and `true`, not `"12"`. A color is `"#RRGGBB"`. A length is in points, 72 to the inch, unless the row says otherwise. `null` clears a row that allows it.
- A file named in `args` is a local path, relative to the directory you run the command in.

## The rules of a batch

1. Operations run in order. Each address is looked up when its turn comes, in the document as the operations before it left it. After position 1 is deleted, the old position 2 is position 1.
2. When one operation fails, nothing is written. Correct it and run the whole batch again.
3. Put them in this order: first deletes, the highest position first; then adds, and sets that replace a whole text; then all other changes, with the new positions. A batch that changes an object and later shifts its position is refused with `OPS_INVALID`.
4. When that order is not possible, use two commands: the second edits the output of the first.

The CLI opens the saved file again and reports what it finds. Entry n of `ops` in the result answers operation n:

| In the result | Means |
|---|---|
| `at` | The object's address after the whole batch; use it in the next command |
| `now` | All rows of the object as the saved file holds them. Compare them with what you wanted |
| `at` without `now` | The object was deleted, by this operation or a later one |
| `returned` | What the action gave back, such as a count |
| `{}` | The action was done; it names no object and gives nothing back |

Success means the change is in the file. It does not mean that the result looks good.

## Outputs

- A command that writes one file needs `--out <path>`. The extension must fit the format, and the directory must exist. An existing file is replaced only when you add `--overwrite`.
- A command that writes several files needs `--out-dir <path>`. That directory must **not** exist: the command creates it. Choose a new name each time.
- `edit` writes a new file and leaves its input as it was. To change a file in place, name it twice: `aspose-foss <product> edit <file> --ops <ops file> --out <file> --overwrite`. Do this only when the user wants the original replaced. When the command fails, the original is untouched.
- Tell the user about every entry of `warnings`. `NETWORK_BLOCKED` means that the document points to something on the network, which was not fetched.

## Passwords

A password never goes into an argument, an ops document or any other file. The CLI reads it from an environment variable, and you give only the variable's name: `--password-env <variable>`, or an argument whose name ends in `Env`. A product whose page shows no `--password-env` opens no file with a password: ask the user for a copy saved without it.

**When the user gives you a password, set the variable yourself** in the shell that runs the command, then pass its name. Do not ask the user to set it. Any name will do:

```text
PowerShell:  $env:DOC_PASSWORD = '<password>'; aspose-foss <product> read <file> --password-env DOC_PASSWORD
bash, zsh:   export DOC_PASSWORD='<password>'; aspose-foss <product> read <file> --password-env DOC_PASSWORD
```

- Each line sets the variable and runs the command at once, which works also where every command starts a new shell.
- Single quotes pass the password unchanged. Write a `'` in it as `''` in PowerShell and as `'\''` in bash.
- Ask the user for the password only when you do not have it. An edited file keeps its password. A product without `--password-env` cannot open a file with a password.

## Errors

On failure the exit code is not 0 and stderr holds `{"error": {"code", "message", "details"}}`. In `details`, `index` is the operation that failed, counted from 0; `requested` is what you wrote; **`available` is the list to pick from** (at most 50 entries; `availableCount` is then the total). Never send the same command again unchanged. Go by `code`: a shell that wraps the command can replace the exit code by 1.

| Exit | Codes | What to do |
|---|---|---|
| 2 | `USAGE_ERROR`, `OPTION_INVALID` | Correct the command line: pick from `available`, or read `--help` |
| 3 | `FILE_NOT_FOUND`, `FILE_ACCESS_DENIED` | Check the path in `details.path`; the file can be open in a program |
| 3 | `PASSWORD_REQUIRED`, `PASSWORD_INVALID` | The file, or a certificate, needs a password, or another one: ask the user for it and set the variable yourself, see Passwords. Your product's page says which option takes it, and which command takes none |
| 3 | `FILE_CORRUPT` | The file is damaged or of another format. For a product without `--password-env` it can also have a password: ask the user whether it has one, and if so, for a copy saved without it. Otherwise tell the user; another command will not open it either |
| 3 | `FILE_TOO_LARGE` (over 512 MB) | Tell the user |
| 4 | `OPS_INVALID` | Correct operation `index` as the message says |
| 4 | `ADDRESS_NOT_FOUND`, `ADDRESS_AMBIGUOUS`, `PAGE_NOT_FOUND` | Pick from `available`, or read the file again |
| 5 | `OUTPUT_EXISTS`, `OUTPUT_UNWRITABLE` | Use another name or an existing directory; see Outputs |
| 6 | `FORMAT_UNSUPPORTED` | Use an extension or format from `available`. Renaming a file does not convert it |
| 6 | `FEATURE_UNSUPPORTED` | The engine cannot do this. Do not try variants: do what the message says, or tell the user |
| 6 | `ENGINE_ERROR` | The engine refused. Correct the value the message names; otherwise tell the user |
| 1 | `INTERNAL_ERROR` | A fault in the CLI. Tell the user the message |

## Ask before you guess

| To learn | Run |
|---|---|
| The options of a command, with their values | `aspose-foss <product> <command> --help` |
| The keys of a command's result | `aspose-foss schema <product>/<command>` |
| Every kind, row, add and action with its arguments | `aspose-foss schema <product>/ops` |

In `schema <product>/ops`, a row with `"set": true` can be written and the others are only read; `only` names the type of object that has the row; `in` is the kind of parent an add needs. The answer is one line of up to 40,000 characters. When your tool cuts it off, send it to a file and search that file for `"name":"<name>"`.
