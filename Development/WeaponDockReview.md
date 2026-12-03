# Weapon dock review — 2026-12-03

Scope: bottom-center five-slot weapon selector only. Canonical main menu and other HUD elements unchanged.

Reference: Apple Liquid Glass announcement, 2025-06-09, and Apple HIG Materials. The shared translucent dock and subtle edge hierarchy informed this design. This implementation deliberately uses ordinary uGUI alpha compositing; it is not Apple's adaptive refraction or a scene-blur implementation.

https://www.apple.com/newsroom/2025/06/apple-introduces-a-delightful-and-elegant-new-software-design/

https://developer.apple.com/design/human-interface-guidelines/materials.md

Dock 392x80, slots 68 at 76-pixel spacing, icons 54, numbers 14. A shared 48x96 cached atlas supplies rounded fills and thin edges. No custom shader, fullscreen pass, render texture or per-frame atlas allocation was introduced.

Verified in a bounded 20FPS Unity session:

- Fresh 1920x1080 and 1280x720 captures inspected with view_image; numbers, icons and selected edges remain separate.
- Selection of owned slots 1 and 2, and unowned slot 5: exactly the intended frame highlighted; only owned weapon icons visible.
- Carrying with bare hands: no weapon frame highlighted.
- Pause and return: one dock, all five price labels hidden.
- Runtime and Editor compilation passed; Unity console had zero errors.
- Editor exited cleanly; exact prior preferences and saves restored.

This verifies the Editor implementation. A new standalone build has not been produced for this UI-only change.
