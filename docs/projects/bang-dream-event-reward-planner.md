# BanG Dream! Event Reward Planner

This is the first project in [Junn Project Hub](../../README.md). It helps estimate Event PT, event badges, challenge points, regular lives, and reward progress. The calculator works without an account; signed-in users can save plans.

This is an independent fan project and is not affiliated with or endorsed by BanG Dream! or its publishers.

## References and credit

- [通常演出預測計算器](https://jason122122.github.io/event-calculator/) by 巧克力 — a reference for BanG Dream! live reward calculations.
- [Haneoka.org Live Rewards](https://haneoka.org/intl/en/live-rewards/) — a reference for live reward data.
- [Haneoka.org event pages](https://haneoka.org/intl/en/events/10/) — event end dates are read from the listed event details. On each page load, the planner checks from event 9 forward, skips ended events, and uses the first event whose end time is still ahead. If the next event page is not published, the latest ended event is shown and the user can enter a deadline manually. Haneoka's displayed event times are interpreted as UTC and converted to the visitor's local time.

These are references, not dependencies; this planner is independently implemented. Please check the linked sources for their current data and any updates.

## Inputs and assumptions

- Event PT targets use the standard target list; fixed Event SR rewards are marked at 75,000, 125,000, 200,000, 300,000, and 525,000 PT.
- Badge rewards default to one maxed character at 475,000 badges. Reward names, costs, and quantities can be edited. Common quick-adds include a 75,000-badge character, a 475,000-badge maxed character, and three 100,000-badge gacha tickets.
- The rank table uses the supplied 0%-bonus free-live yields per flame spent (Event PT / badges / CP): D 75/90/15, C 125/150/20, B 175/210/25, A 250/300/30, S 375/450/40, SS 500/600/50. Challenge-live base yields per 200 CP (Event PT / badges) are D 1,500/2,150, C 2,000/2,650, B 2,750/3,400, A 3,500/4,150, S 4,500/4,900, SS 5,500/5,650.
- Character/point bonus and snapshot/item bonus are separate: `floor(base × (100 + character bonus %) / 100)` applies to Event PT, and `floor(base × (100 + snapshot bonus %) / 100)` applies to event badges. Challenge-point gain is unaffected by either. Regular-live results scale with flames used per play. Challenge lives use their own rank and bonuses and cost exactly 200 CP.
- Optional skips are configured in the regular/free-live section with separate character/point bonuses, snapshot/item bonuses, and a skip score rank. Select the flame amount to spend (10, 13, or 16); the calculator derives one, two, or three skipped free lives from that amount and deducts it from the existing flame supply before regular-live capacity is calculated. Each skipped live uses the selected skip rank and bonuses. Challenge-live skip usage is not modeled separately.
- Flame supply is `current flames + full days remaining × flames gained per day + future ad resets × ads per reset × 10`. Ads are optional and capped at two per reset. The calculator assumes ads reset at 03:00 UTC+8, shows the next reset in the visitor's local browser timezone, and counts resets through the event end. Date/time mode uses local time for the deadline; daily flame gains count only for each complete 24 hours remaining.
- When a plan is short on flames, the outlook can recommend the minimum additional ads per reset that cover the gap. If ads alone are insufficient, it may recommend using more natural flame regeneration, up to 30 flames per day, together with two ads per reset; it keeps the shortfall message when those assumptions still cannot reach the goals. When both goals are projected to be reached early, it estimates the local date and time they become reachable. These are estimates based on the entered flame income and reset schedule; they do not assume missed regeneration or advise sacrificing sleep.
- The plan estimates the minimum regular lives needed to reach both goals while accounting for CP earned from regular and modeled skipped lives. It shows average CP earned per day from daily flame income and ads. If today's regular lives can reach the next fixed Event SR PT checkpoint, it recommends holding CP; if one challenge live plus today's regular lives can reach it, it recommends that combination. Otherwise it favors reaching both goals or a checkpoint and uses the selected threshold against projected CP to decide when to spend.
- Two charts show Event PT or badges on the left axis and challenge points on the right. Each planned live appears as a step. Hover for an estimate; click within 10 screen pixels of a plotted point to pin it until clicking an empty part of the graph or clearing the selection. Expand a chart to make it full width with the other chart below it; exit expanded view to restore the side-by-side layout.
- Estimated play time counts planned regular lives, modeled skips, and suggested challenge lives at up to five minutes per live. The separate per-day estimate divides daily flames (including ads) by flames used per play, then applies the same five-minute assumption.
- Unboosted live yields and changes to rank or bonus during the event are not modeled.

## Defaults

Calculator defaults are centralized in [`DEFAULT_SETTINGS`](../../src/routes/+page.svelte). The `defaultBadgeReward` object controls the initial reward name, badge cost, quantity, and selected quick-add preset.
