# Tasks: Gift shop landing page (Phase A)

- [ ] T001 The owner approves the look, the spec and the plan
- [ ] T002 `ecommerce/` folder, build, `shop.yml`; `deploy.yml` skips shop-only changes
- [ ] T003 Page without 3D at 360, 390, 768 and 1440 px, with still pictures
- [ ] T004 Gift finder
- [ ] T005 Tests A to D
- [ ] T006 3D scene: box, train, three stops
- [ ] T007 Opening once, scroll-led ride, menu jumps
- [ ] T008 Fallbacks: no WebGL, failed file, data saver, reduced motion
- [ ] T009 Tests E to H
- [ ] T010 The owner tries it on their own phone, and on one cheaper Android phone

## Test list

| Test | Passes when |
| --- | --- |
| A. Sizes | No sideways scrolling and no cut text at 360, 390, 768 and 1440 px |
| B. Buttons and links | Every one works by touch and by keyboard, is at least 48 px high and has a name |
| C. Gift finder | Every mix of children and budget gives the right button text |
| D. Accessibility | An axe check finds no serious problem; text contrast is at least 4.5:1 |
| E. 3D scene | Draws at each stop, matches the approved pictures, no console errors |
| F. Without 3D | WebGL off, 3D file blocked and data saver each show the still pictures |
| G. Reduced motion | Two screenshots a second apart are the same |
| H. Weight and speed | First screen under 1 MB; Lighthouse targets met; drawing stops when the scene is off the screen |

Tests in a cloud computer can't prove smoothness on a real phone. T010 does that.
