# Camera follows a model that acts

The owner asked that when a model does an action, the camera focuses on it automatically. That change is on `cursor/camera-follow-action-514e`, targeting `claude/adoring-hamilton-s5yohc`.

Display only. When a model acts, or becomes the active model, the camera centres on it and follows it until the action ends. A drag, pan, zoom or Fit leaves the model. The aim view keeps the camera. Rules, protocol, records and hashes are unchanged.

Check: `tools/web/ui-check.mjs` includes "an action brings the camera to the model that acted".
