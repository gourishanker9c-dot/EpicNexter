# EpicNexter AI · 0.2

A free Windows x64 desktop prototype for local chat with optional, per-message cloud inference. No subscription or EpicNexter account is required. No model weights, credentials or commercial GPU credits are bundled.

![Captured frames from a real Dory run](EpicNexter-demo.gif)

## Start locally

1. Download the Windows package and extract it. If building from source, run Build.cmd on Windows with the .NET Framework 4.x compiler installed. The preview is unsigned. Review the code before running it and leave Windows security protections enabled.
2. Open EpicNexter.exe or use Install.cmd to copy the executable to a folder of your choice. No administrator access is required. To remove the app delete that copy. Runtimes and model downloads are separate.
3. Choose Qwen 2.5 via [Ollama for Windows](https://ollama.com/download/windows) for a new installation. Select **Set up & start**. Confirm the size before downloading. Downloads use the running service's storage settings. Progress is per layer. Start Ollama manually if necessary. The service may keep running after the app closes.
4. Enter a message and press Send. Local chat calls only the selected loopback service. Use trusted installations. Up to four earlier exchanges are held in memory. Clear or change models to reset them.

## Existing Dory setup

This preset requires the developer's compatible Dory runtime layout on D drive with the model and original runtime folders. See the constants at the top of Studio.cs. It reuses a matching Dory server on loopback port 18089 or starts a CPU process with 4,096 or 16,384 tokens depending on free RAM. It uses up to eight CPU threads. Only processes started here are stopped by the app. A running server retains its settings. Open Hermes requires an existing Dory profile and a working Hermes CLI. Hermes tools may contact external services.

The hardware scan includes Windows display devices and the first NVIDIA adapter reported by nvidia-smi when available. Free RAM determines the suggested model size. Ollama manages its own GPU placement. The Dory preset has no GPU offload.

## Optional Modal connection

Keep the checkbox off for local-only use. Before enabling it, configure these process environment variables outside the repository.

- EPICNEXTER_MODAL_URL — your own HTTPS endpoint ending in .modal.run/v1
- EPICNEXTER_MODEL — your deployed model ID
- EPICNEXTER_KEY_FILE — absolute path to a private text file containing only your endpoint bearer token. Never use a Modal administrative token.

Start a local model first. Cloud mode asks before sending each new prompt. Earlier local messages are excluded. Declining cancels the request. If a cloud call fails, the app turns cloud mode off and tries the selected local model. This can require setup or a download confirmation. A timeout may still incur provider charges. This is a fallback on errors, not a credit monitor. Set spending limits with your provider.

## Verification

Run EpicNexter.exe --check in a writable folder for offline tests of model selection, both local API formats, cloud isolation and HTTP 402 fallback. Keep check.txt and error.txt private. The included GIF shows selected frames captured from a real local CPU inference run with hardware information masked. It is not a speed benchmark. Live cloud inference, GPU placement, and fresh model downloads have not been validated in this release.
