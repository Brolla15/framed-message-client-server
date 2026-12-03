# Design note

## Approach

Four projects: a protocol library shared by client and server, the client, the server and the tests. Client and server
parse frames with the same `FrameReader`, which reads exactly the announced number of bytes however TCP splits them.
The server stores one message at a time across all connections: output file first, then the database.

The protocol has no acknowledgement, and adding one would break the strict protocol. The outcome travels through TCP
instead: after its last frame the client closes its sending side and waits. The server closes normally once everything
is stored, or with a TCP reset if it rejected a frame or could not store a message.

## Assumptions

1. `END` and `KRAJ` have one field instead of four, so they go to the file but not to the table. They do not end the
   transfer; only end of input does.
2. Currency is checked for format only (3 ASCII letters or digits). A check against ISO 4217 would reject the sample's
   HRK, retired in 2023.
3. "Alphanumeric" includes non-ASCII letters, because the Croatian sample uses `ČĆŽŠĐ` as a transaction ID.
4. Amounts use `.` as decimal separator, may be signed, and are parsed with the invariant culture. The Croatian culture
   would read `100.50` as `10050`.
5. Line breaks inside a payload are written as the text `\r` and `\n`, so each message stays on one line.
6. The output file is appended to and `transaction_id` is not unique, so sending a file twice stores it twice.

## Error handling

| Situation | File | Database | Connection | Client exit code |
|---|---|---|---|---|
| Valid transaction | line | row | stays open | 0 |
| `END` / `KRAJ` | line | none | stays open | 0 |
| Valid frame, content not a transaction | line | none, error logged | stays open | 0 |
| Invalid frame (length 0 or > 4096, truncated) | none | none | reset | 3, or 2 if found in the client's file |
| File or database write fails | as far as it got | none | reset | 3 |
| Database unreachable at server start | | | port never opens | server exits with 1 |

Invalid content does not end the connection, because the next frame boundary is still known; an invalid frame does.
Logs name the connection, frame number and broken rule, never the payment data.

## Trade-offs and limitations

- **File and database share no transaction.** If the insert fails, the line stays in the file and the client gets a
  reset. A two-phase commit would be out of proportion here.
- **`numeric` without precision** stores amounts exactly as received (`100.50`); a fixed scale would round silently.
- **Integration tests use real PostgreSQL** through Testcontainers, so they check the real migrations but need Docker.
- **Docker Desktop's port forwarding turns a reset into a normal close** (verified). A client on the host talking to the
  server in Docker then reports success even if the server rejected a frame; the server log is always correct. Clients
  inside the Docker network, or talking to a server outside Docker, do see the reset.
- ISO-8859-2 maps every byte to a character, so wrongly encoded input cannot be detected. No TLS or authentication.
