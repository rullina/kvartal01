# I-24 · Restore a checkpoint in Unity

[Design I-24 for rullina/kvartal01](../map/ideas.md#i-24--menus-settings-and-checkpoints) calls for resuming after a restart. The preview tests position and view direction in a separate test slot.

## Editor check

1. Open `unity/Kvartal01` in Unity 6000.3.30f1. Choose [Open the checkpoint preview](editor-menus.md#previews-and-checks) in the Kvartal menu. Canceling the save dialog leaves the open scene unchanged.
2. Press Play. Station A shows a blue block. Switch to **Station B**. Expect an ochre block and different coordinates and angles. Select **Save** and check the write confirmation. See [CheckpointPreviewPanel.cs labels](game-text.csv) for the original wording.
3. Exit Play. For a cold test, close and restart the Editor. Reopen the preview and press Play. It always starts at A. Select **Restore**. Expect the view from B with the saved coordinates, yaw and pitch. Repeat after saving A if desired.
4. On first launch without a preview file, Restore reports no checkpoint and leaves the camera in place. A corrupt or inaccessible file must also leave the camera in place. The local test checks corruption only in its own temporary directory. No manual corruption test is needed.

The preview generates the scene and materials in the ignored `Assets/Generated/CheckpointPreview/` directory. The startup scene and Build Settings stay unchanged. In Play mode, only an explicit save writes `Application.persistentDataPath/Kvartal.CheckpointPreview/view-v1.save`. Reading never creates it. The real `checkpoint.save` and global slot path stay untouched.

## Automated check

```sh
sh 'unity/Kvartal01/Tests~/CheckpointPreview/check.sh'
```

The script compiles the same C# preview adapter and existing `CheckpointStore`. Six separate .NET processes check reading without writing, saving, cold reads of coordinates and angles, replacement, a cold read of the replacement and rejection of a corrupt file. They also check that a neighboring file named like the regular slot stays unchanged. These checks passed on Linux.

The `CheckpointPreviewPanelTests` EditMode test uses a hidden temporary scene and separate directory. It applies the saved position and direction to a new camera. An empty or corrupt slot must leave the camera in place. On an earlier base, [GameCI ran import, EditMode and a Win64 build](https://github.com/rullina/kvartal01/actions/runs/50337708837/job/155281927897). A manual cold Editor restart and native Windows run remain outstanding.
