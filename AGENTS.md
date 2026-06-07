# THAVYN Agent Guidelines

## Communication

- Explain decisions with scientific, structured, evidence-based reasoning.
- State assumptions and uncertainty when repository evidence is incomplete.
- Write user-facing content in natural, clear Vietnamese.

## Engineering

- Prefer small, maintainable changes that follow existing project patterns.
- Keep website components simple, semantic, accessible, and mobile-first.
- Do not add a backend, Supabase integration, or WinUI 3 app unless requested.
- For WinUI 3/C# work, follow Microsoft async patterns and never block UI threads.
- Add comments only when they clarify non-obvious behavior.

## Product Safety

- Prioritize checksum and version verification for downloader or installer logic.
- Provide clear error handling and user-friendly Vietnamese messages.
- Never invent or expose private download URLs.
- Never commit secrets, API keys, tokens, credentials, or private URLs.

## Design

- Avoid generic AI-looking layouts and unnecessary visual effects.
- Use clear hierarchy, accessible contrast, calm spacing, and responsive layouts.
- Design for Vietnamese driving-school students and their parents first.

## Verification

- Run relevant lint, type, build, and browser checks after implementation.
- Report checks that could not be run and any remaining placeholders.
