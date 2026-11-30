# RouteWatch PT6 - Test and Verification Record

**Course:** ITSD81 — Desktop Application Development
**Authors:** Charles C. Dimakuta, Jayvhine Mae Lumapas
**Repository:** https://github.com/ialil/actt6

## Automated Test Suite

- **Command:** dotnet test RouteWatch.sln --verbosity normal
- **Result:** 9 passed, 0 failed, 0 skipped (TC01-TC08 plus ExampleHttpHandlerTest).

| Case | Status | Summary of Verification |
|---|---|---|
| TC-01 | Passed | Verifies valid BR-001 refresh requests the selected branch, persists fields/UTC timestamps, and rejects branch mismatch without altering stored data. |
| TC-02 | Passed | Verifies HTTP error responses fail the refresh and leave previously persisted shipments unchanged. |
| TC-03 | Passed | Verifies invalid JSON fails the refresh and leaves previously persisted shipments unchanged. |
| TC-04 | Passed | Verifies repeated branch-001.json refreshes create no duplicates, branch-001-update.json updates TRACK-01 and inserts TRACK-03 while keeping TRACK-02, and empty-001.json deletes nothing. |
| TC-05 | Passed | Verifies branch isolation for BR-001 and BR-002 (including separate TRACK-01 records) across queries and summaries. |
| TC-06 | Passed | Verifies InTransit filtering displays matching shipments while status summaries reflect the full branch collection, and All restores all branch items. |
| TC-07 | Passed | Verifies CSV output includes exact headers (TrackingNumber,Origin,Destination,Status,LastUpdatedUtc) and properly escapes commas, quotes, and newlines. |
| TC-08 | Passed | Verifies file-backed SQLite records persist across context disposal and reopening in a new ShipmentDb instance. |

## Manual Acceptance Checks

- **MA-01 (Responsive External Operations):** Verified against HubLink-Local-Server (http://127.0.0.1:5080, branch BR-001). With Use delay test (MA-01) enabled, the UI displayed the loading status, remained responsive during the 10-second delay (allowing status filter interaction while preventing overlapping refreshes), and saved retrieved shipments upon completion. Cleared the delay test toggle afterward and verified that stopping the local HubLink service reports a clear failure message while preserving previously saved records.
- **MA-02 (Self-Contained Application Release):** Published with dotnet publish .\RouteWatch.Desktop\RouteWatch.Desktop.csproj -c Release -r win-x64 --self-contained true -o .\publish\win-x64. Verified RouteWatch.Desktop.exe, appsettings.json, and all Avalonia/.NET runtime dependencies exist in .\publish\win-x64 and launched RouteWatch.Desktop.exe directly outside Visual Studio with working local persistence and filtering.
