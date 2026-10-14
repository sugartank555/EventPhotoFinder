# CDShot homepage redesign

## Scope and reference

The existing Razor homepage was redesigned directly in the repository. The CDShot name and selected camera/CD logo are retained. The visual reference is [Vander Hotel](https://www.vanderhotel.com/), inspected in a browser at desktop and mobile sizes on 14 October 2026. Observed design cues include centered oversized typography, small photographs around the hero, generous spacing, numbered sections and contrasting light/dark compositions. The implementation uses original CDShot copy and the three Unsplash photographs already used by this project; no Vander assets were copied. No claim is made about Vander's animation libraries.

No README or AGENTS.md was found in the repository or its checked parent directories. Existing integration documentation in PHOTOGRAPHER.md, SHARED_ALBUM.md and R2_STORAGE.md informed the content and navigation.

## Files

- `EventPhotoFinder/Views/Home/Index.cshtml`: hero, six editorial sections, album entry, FAQ and final CTA.
- `EventPhotoFinder/Views/Shared/_LayoutGioiThieu.cshtml`: scoped homepage layout, sticky header, responsive navigation and footer.
- `EventPhotoFinder/Views/Shared/_HomeStudioCta.cshtml`: role-aware studio CTA using existing registration, photographer and admin routes.
- `EventPhotoFinder/wwwroot/css/gioi-thieu.css`: design tokens, responsive layouts, focus styles, transitions and reduced-motion rules.
- `EventPhotoFinder/wwwroot/js/gioi-thieu.js`: accessible mobile navigation, album-route validation, CTA focus and progressive scroll reveals.
- `EventPhotoFinder.Tests/Client/home-tests.cjs`: tests for album navigation, unsafe URL rejection, generated-token case preservation, CTA focus and mobile-menu behavior.

## Page structure

Header → centered photography hero → 01 Find your moment → 02 Explore events / open a shared album → 03 For photographers → 04 How it works → 05 Immersive photography → FAQ → 06 Final CTA → CDShot footer.

The application has no public event-directory endpoint or consent setting for listing albums. The Explore section therefore explains private link/QR access and provides an album opener rather than exposing private albums or inventing events. An entered valid token or custom slug opens the existing `/a/{token}` route. Full links must belong to the current origin. Generated hexadecimal tokens retain their exact case because the server hashes their original strings; custom slugs normalize to lowercase. Password, expiry, download rights and face-search eligibility remain enforced by the existing controller.

The photographer CTA goes to account registration for anonymous users, album creation for photographers, or the dashboard for administrators. Controllers, models, routes, database schema, authorization and antiforgery protections were not modified.

## Interaction and accessibility

- Brief hero text entrance, fade/translate reveals with IntersectionObserver, subtle photo hover, moving link arrows and underline transitions.
- Sticky header changes its background/border after scrolling. No parallax, scroll hijacking, video, slideshow or animation library was added.
- Mobile menu exposes expanded state, supports Escape and focus cycling, prevents interaction with background content, and closes on navigation or breakpoint changes. Login/create-album remains visible in the header.
- The find-photo CTA scrolls to the existing-album entry and focuses its labeled input. Errors are announced in an alert region.
- Native details/summary FAQ, a skip link, visible keyboard focus, meaningful photo alt text and reduced-motion support.
- Content and navigation remain visible without animation support. With JavaScript disabled, the page explains how to open the received album link directly.

## Performance

Photos use bounded image widths, responsive srcset/sizes, explicit dimensions or aspect ratios, and asynchronous decoding. The main hero photo is prioritized; below-fold photos are lazy-loaded. Images are illustrative Unsplash assets, not requests to private Drive/R2 galleries. No recognition requests run on page render.

The homepage layout no longer loads Bootstrap CSS/JS. Its CSS is scoped to `.cd-home`; other layouts continue using their original styles. System-font fallbacks avoid a new web-font dependency. Reveals animate opacity/transform and stop observing completed elements. The header uses an observer instead of a continuous scroll handler.

## Verification

- `dotnet build EventPhotoFinder/EventPhotoFinder.csproj --no-restore -c HomeValidation`: passed, zero warnings and errors.
- `dotnet test EventPhotoFinder.Tests/EventPhotoFinder.Tests.csproj --no-build --no-restore -c HomeValidation`: 129 passed, zero failed/skipped, reported test duration 45 seconds.
- `node EventPhotoFinder.Tests/Client/home-tests.cjs`: passed.
- `node EventPhotoFinder.Tests/Client/gallery-tests.cjs`: passed.
- `node --check EventPhotoFinder/wwwroot/js/gioi-thieu.js`: passed.
- `git diff --check`: passed.
- Browser checks at 360, 390, 768, 1024 and 1440px: document scroll width equaled document client width at each size; no elements exceeded the right edge.
- Verified hero, Explore, photographer, How it works, story, FAQ and footer compositions; viewed tablet and mobile screenshots.
- Verified mobile-menu toggle/Escape, album CTA focus, invalid-link errors, FAQ activation by keyboard, and login/registration links. Both account pages retained antiforgery tokens and did not load homepage CSS.
- Viewed photos loaded successfully as their sections were visited. No warning/error console entries were captured during the checked browser flows.
- Before/after and responsive screenshots were saved in the task visualization directory.

The first sandboxed .NET test attempt could not connect to its testhost socket. The subsequent permitted run completed successfully. Local browser verification used the actual ASP.NET application, not a standalone HTML demo.

## Limits

No public event directory was added. Actual album access requires a valid studio-provided link. The existing automated integration tests use their configured SQLite/test services; real SQL Server, live face-model accuracy and live Drive/R2 credentials were not exercised by this UI task. Lighthouse/Core Web Vitals scores were not measured. Illustrative photos still depend on Unsplash availability. The existing Privacy page contains placeholder copy and requires the site's approved policy; no legal text, social destinations or support contact details were invented.
