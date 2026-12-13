# Overview

The svelte pack binds LiteSpec to a Svelte web frontend. Selecting `svelte` applies every page in this folder with its checks and lints. Read the pages below in order when starting frontend work, then load only the pages each task touches.

## Reading Order

- [Stack](stack.md): rendering modes, file layout, data loading, and the pinned versions.
- [Structure](structure.md): the frame, routes, and modules layout with use-case marks.
- [Data](data.md): the generated client, the problem type, and the shared form entry point.
- [Components](components.md): composites, page-code refusals, and typed boundaries.
- [Rendering](rendering.md): route metadata and the error surface.
- [UI Package](ui-package.md): the upstream primitives, the block registry, extension points, and the route lint rules.
- [Testing](testing.md): Vitest logic tests and Playwright route and evidence tests.
- [Golden Slice](golden-slice.md): one complete end-to-end Svelte vertical slice in v7 style.

## Extensions

These extensions apply to a Svelte frontend only, and a project selects each one when its criterion holds.

- [Public Surfaces](ext/public-surfaces.md): the hold timer, the public shell, the printable ticket and the tenant color check for pages a person reaches without signing in.
- [Check-In](ext/check-in.md): the check-in panel and the sync line for a desk that admits people by code and keeps working offline.
