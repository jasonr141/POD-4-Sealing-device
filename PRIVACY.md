# Local data handling

POD 4 has no telemetry or external reporting. Scanning uses local configuration files, a user environment lookup and a fixed Windows PowerShell query for process names, selected Python module names and TCP metadata. The process query may inspect command lines locally. The tool does not send them anywhere. Building with the .NET SDK requires downloading dependencies.

Settings and backups may contain secrets. The app uses Windows Data Protection under the current user for its recovery file. Other software running as that user may be able to decrypt it. Keep the folder private. A system crash during file replacement may leave a temporary file beside the original.

The optional text summary contains configuration status, key presence, profile match status and a timestamp. It omits TCP addresses, process IDs, key values and file contents. Choose a local destination outside synced folders if you want it kept on the PC. Review any report before sharing.
