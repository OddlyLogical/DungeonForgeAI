# Provider SDK v1

Build a .NET class library referencing DungeonForge.AI.Contracts. Implement IProviderPlugin with a stable ID, assembly version, supported SDK major, advertised capabilities, configuration schema, and an IAiProviderFactory. The factory kind must match the plugin ID. A sample class library lives under samples/DungeonForge.SampleProvider.

Plugins are trusted in-process code. They run with full application privileges and can access any resource available to the application. Review the code and publisher before approving a binary. Enable only DLLs you intend to execute. SDK v1 supports a single DLL with the shared contracts and framework dependencies.

Choose a plugin directory and a separate approval file. Copy the reviewed DLL to the directory, calculate its SHA-256 with PowerShell Get-FileHash, and write an explicit JSON approval:

```json
[
  {
    "Id": "sample-echo",
    "Version": "1.0.0",
    "SdkMajorVersion": 1,
    "AssemblyFile": "DungeonForge.SampleProvider.dll",
    "Sha256": "REPLACE_WITH_REVIEWED_ASSEMBLY_SHA256",
    "EntryType": "DungeonForge.SampleProvider.ExamplePlugin"
  }
]
```

Set DUNGEONFORGE_PLUGIN_DIR and DUNGEONFORGE_PLUGIN_APPROVALS to the plugin directory and approval file before starting the studio or CLI. Only approved files are examined. The loader checks the declared SDK compatibility and verifies the exact assembly bytes before loading. Updating a plugin requires approving the new hash. Duplicate kinds cause startup to fail.

The sample echo plugin exercises discovery and factory registration. Use a JSON-schema-capable provider to run the storyline pipeline. The current host accepts only loopback endpoint settings and assumes approved code will honor its offline operating mode.
