# Tasks: Gift shop landing page (Phase A)

- [ ] T001 The owner chooses look A or B and approves the spec and the plan
- [ ] T002 `ecommerce/` folder, build, `shop.yml`; `deploy.yml` skips shop-only changes
- [ ] T003 Page without 3D at 360, 390, 768 and 1440 px, with still pictures
- [ ] T004 Gift finder
- [ ] T005 Tests A to D
- [ ] T006 Blender film: the gift opens, then books, toys and return gifts, in phone and computer shape
- [ ] T007 Scroll moves the film both ways; menu jumps
- [ ] T008 Fallbacks: failed film, data saver, reduced motion
- [ ] T009 Tests E to H
- [ ] T010 The owner tries it on their own phone, and on one cheaper Android phone

## Test list

| Test | Passes when |
| --- | --- |
| A. Sizes | No sideways scrolling and no cut text at 360, 390, 768 and 1440 px |
| B. Buttons and links | Every one works by touch and by keyboard, is at least 48 px high and has a name |
| C. Gift finder | Every mix of children and budget gives the right button text |
| D. Accessibility | An axe check finds no serious problem; text contrast is at least 4.5:1 |
| E. Film | The right frame shows at each stop, forwards and backwards; no console errors |
| F. Without the film | Film blocked and data saver each show the still pictures |
| G. Reduced motion | Two screenshots a second apart are the same |
| H. Weight and speed | First screen under 1 MB; film under 4 MB on a phone; Lighthouse targets met |

Tests in a cloud computer can't prove smoothness on a real phone. T010 does that.
