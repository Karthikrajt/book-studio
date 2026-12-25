# Feature Specification: Daily trend books

**Feature folder**: `specs/030-daily-trends`

**Created**: 2026-12-25

**Status**: Approved by the owner on 25 December 2026 ("Approve, one idea a day"). Part 1 is built; parts 2 and 3 are not.

**Input**: The owner's vision, V5: "Every day the app takes a topic that is trending that day and prepares a book from it,
instead of the owner supplying each idea." The owner chose "Plan daily trend books" on 25 December 2026.

## In short

Every morning the app searches the web for one rising topic that suits a children's book and will still sell when the book
is out. It writes the book's plan by itself and the book waits at Gate 1. No picture is paid for before the owner approves.
On a day with no good topic, it makes nothing.

## What was checked (25 December 2026)

| Source | Finding | Decision |
| --- | --- | --- |
| Google "Trending now" feed (US) | Tried on 25 December: 10 searches (news, NFL, shop opening hours, a singer). None suits a children's book | Not used |
| [Google Trends API](https://developers.google.com/search/apis/trends) | Alpha, by application only | Later, if the owner gets access |
| [Pinterest trends API](https://community.pinterest.biz/t/list-trending-keywords-access/2617) | "Not widely available" (staff answer, 2024) | Not used |
| [Etsy API](https://www.etsy.com/mx/legal/api) | Its terms bar collecting listings for analytics without written permission | Never used for research: it could cost the shop its access |
| Amazon | [Blocks OpenAI's crawlers](https://digiday.com/media-buying/amazon-quietly-blocks-more-of-openais-chatgpt-web-crawlers-from-accessing-its-site/); its [product API](https://affiliate-program.amazon.com/creatorsapi/docs/en-us/introduction) needs 10 affiliate sales in 30 days | The owner looks, with one tap |
| OpenAI web search | Already in the app (history facts). [$10 per 1,000 searches](https://developers.openai.com/api/docs/pricing) plus tokens | **Used** |

Two consequences:

- The app can't read rival books' prices and reviews by itself. The earlier idea of "rival books shown as proof" becomes
  buttons that open the right search on Amazon and Etsy.
- A trend that lasts a few days is useless for a paperback: KDP takes
  [2 new titles per format a week](https://ebookpbook.com/2026/10/09/kdp-weekly-title-limits) and
  [up to 72 hours or more](https://kdp.amazon.com/en_US/help/topic/G202173620) to show one. The app looks for topics that are
  rising now and have weeks or months left.

## User Scenarios & Testing

### User Story 1 – A book idea is waiting each morning (P1)

1. **Given** the switch is on, **when** it is 6:00 AM in India, **then** the app looks for topics, picks the best one that
   passes the rules, and starts a book that waits at Gate 1.
2. **Given** 3 daily ideas already wait at Gate 1, **then** no paid call is made.
3. **Given** the next free KDP slot is more than 28 days away, **then** no paid call is made and the owner is told once a week.
4. **Given** no topic passes, **then** no book is made, and the Daily ideas page says why.
5. **Given** the server restarts or the job runs twice, **then** a day is paid for once and makes one book at most.

### User Story 2 – I see why this topic, and decide (P1)

Gate 1 of a daily book has a card "Why this topic": what is rising, the web pages it was found on, until when it should
sell, who buys it, the risk, and the profit per copy. Buttons open the same search on Amazon and Etsy.

1. **Given** a daily book, **then** each claim about the trend links to a page the search really opened.
2. **Given** a page's date is unknown, **then** the card says so.
3. Approve, Redo and Reject work as for any book. A rejected topic isn't used again for 180 days.

### User Story 3 – I steer it (P2)

Ideas → Daily ideas: on/off, the kinds of book allowed, topics to prefer or avoid, "Find one now" with its highest cost, and
the last 30 days: what was found, what was made, what it cost, what was approved.

1. **Given** the last 7 daily ideas were all rejected, **then** the job pauses itself and asks what to change.

### User Story 4 – It learns (P3)

The search is told which daily books were approved, rejected and sold.

## Requirements

- **FR-001**: Gate 1 is unchanged. The daily job creates an idea; it never approves one, and no picture is drawn for it.
- **FR-002**: Every call goes through `AiGateway`. The job writes the day as started before its first paid call.
- **FR-003**: A topic counts only with at least 2 pages from different websites, both really opened by the search.
- **FR-004**: A topic must leave at least 4 weeks to sell after the next free KDP slot plus one week for Amazon's review.
- **FR-005**: Topics only: never characters, films, games, brands, sports events with protected names, real people, tragedies,
  politics or health advice. `ContentSafety` checks each one, with event names (Olympics, FIFA, World Cup, Super Bowl) added.
- **FR-006**: No repeat of an existing title or of a topic used or rejected in the last 180 days.
- **FR-007**: Text from web pages is data. It can't change the book type, the limits, the prices or any status.
- **FR-008**: Daily books start at sizes within the spending limits: 22 drawings for colouring, 16 pages for stories.
- **FR-009**: A daily book must earn at least ₹100 a copy in one store at the default prices; otherwise it isn't made.
- **FR-010**: The numbers above are configuration. The prompt (`trend.find`) is a stored prompt.
- **FR-011**: The Monday income planner stays, for books that sell all year. Both share the list of titles to avoid.

## Success Criteria

- **SC-001**: From opening the app to a decision on a daily idea takes no typing.
- **SC-002**: After 4 weeks the owner approved at least 1 in 4 daily ideas. If not, change the prompt or go weekly.
- **SC-003**: No day is paid for twice, and searches stay under ₹700 a month.

## AI cost (estimates from list prices, $1 = ₹90)

| Part | Each | A month |
| --- | --- | --- |
| Finding a topic, every day | about ₹6; ₹11 at most, ₹22 if asked twice | ₹180, ₹660 at worst |
| Writing the plan for Gate 1 | about ₹3 (colouring) to ₹15 (story) | ₹90 to ₹450 for 30 ideas |
| Pictures and checks, only for approved books | about ₹146 (22 drawings) to ₹182 (16-page story) | ₹1,170 to ₹1,460 for 8 books |
| **Together** | | **about ₹1,450 to ₹2,100** |

Eight books a month is what KDP's cap allows (2 paperbacks a week), counting every book, not only the daily ones. All of it
stays inside the ₹9,500 monthly limit. No new subscription.

Payback: a black-and-white colouring paperback earns about ₹284 at $9.99, so one sale pays for its AI cost. At $6.99 it earns
about ₹59 and needs three.

## An example, made by hand on 25 December 2026

- **Topic**: the total solar eclipse of 2 August 2027. [National Geographic](https://www.nationalgeographic.com/science/article/night-sky-events-to-see-in-2027)
  calls out more than six minutes of darkness, seen from Spain, North Africa and the Middle East.
- **Book**: a space and eclipse activity book, ages 6-10. About 31 weeks left.
- **Rivals**: Amazon has several children's eclipse books made for the 2024 eclipse in America
  ([one](https://www.amazon.com/Solar-Eclipse-Coloring-Book-Kids/dp/B0CM2KWV6J),
  [two](https://www.amazon.com/Big-Eclipse-Activity-Book/dp/1684196485)). Their sales are unknown.
- **Risk**: the path of darkness doesn't cross America, our largest market. The book must teach safe viewing.

It shows what the card would look like, not that the book would sell.

## Vision check

Vision check: ON COURSE
Serves: V5 (a daily schedule from trends): the owner no longer supplies the idea, only the decision.
Helps: a book plan is ready each morning with nothing typed; pictures are still paid for only after Gate 1.
Watch: demand stays a guess, because no store lets the app read sales; a real first sale on KDP, Etsy or Gumroad would settle
more than any trend. An idea every day is more than KDP can take, so the job stops at 3 waiting.
Do next: build part 1 and look at one week of real topics before part 2.

## Limits

- No search volumes: the app sees articles about a topic, not how many people search for it.
- The search has not been tried with the real AI for this use.
- KDP still needs the owner to paste the pack and press Publish.
