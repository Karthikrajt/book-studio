# Tasks: Gift shop landing page (Phase A)

- [x] T001 The owner approves the ribbon walk, the spec and the plan
- [x] T002 `ecommerce/` folder, build, `shop.yml`; `deploy.yml` skips shop-only changes
- [x] T003 Page without 3D at 360, 390, 768 and 1440 px, with still pictures
- [x] T004 Gift finder
- [x] T005 Tests A to D
- [x] T006 Blender film: the gift opens, the ribbon leads through the shop and ties the bow, in phone and computer shape
- [x] T007 Scroll moves the film both ways; menu jumps
- [x] T008 Fallbacks: failed film, data saver, reduced motion
- [x] T008a The book you can turn (React Three Fiber), loaded only when reached; React Bits effects
- [x] T009 Tests E to H
- [x] T009a Movement between the pictures, after the owner's first try ("not smooth")
- [x] T011 The children's film as the opening (loop without a join, clouds in depth) and the three doors in place of the walk
- [x] T012 Six products that stand out of their tiles, and the return gift helper with age and matching gifts
- [x] T013 Tests A to H brought up to the new page
- [ ] T014 The owner confirms that the Google Flow film may be used in a shop
- [ ] T010 The owner tries it on their own phone, and on one cheaper Android phone

## Test list

| Test | Passes when |
| --- | --- |
| A. Sizes | No sideways scrolling and no cut text at 360, 390, 768 and 1440 px |
| B. Buttons and links | Every one works by touch and by keyboard, is at least 48 px high and has a name |
| C. Return gift helper | Every mix of age, children and budget shows the right gifts and totals |
| D. Accessibility | An axe check finds no serious problem; text contrast is at least 4.5:1 |
| E. Films | The children's film plays, loops and rests out of sight. At the doors the right picture shows at each stop, forwards and backwards; no console errors |
| F. Without the film | Film blocked and data saver each show the still pictures |
| G. Reduced motion | Two screenshots a second apart are the same |
| H. Weight and speed | The page itself under 1 MB, the children's film under 3.2 MB, the doors under 4 MB on a phone; Lighthouse targets met |

Tests in a cloud computer can't prove smoothness on a real phone. T010 does that.
