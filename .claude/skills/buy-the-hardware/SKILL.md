---
name: buy-the-hardware
description: Prices the parts of a hardware build at South African shops, as a shopping list Louis can order from, each part read on its own product page that day. Use when Louis asks what to buy for a device, what a build or a part costs, where to get a board, a sensor, a camera or a cable, whether a part is in stock, which shop is cheaper, or asks for a parts list, a shopping list or a bill of materials. Holds the parts listed by what each must do, what makes two parts work together read at the maker's page, the price, VAT and stock words read at the shop, the total in rand including VAT with delivery, a buyer's rights, and the list of what was not priced or not verified. Claude never orders. A housing or a bracket to print is design-a-printed-part's, and whether a product is worth building is check-a-product-idea's.
---

# Buy the hardware

A build needs parts, and Louis needs to know what to order, where, and what it costs at his door. The job ends in
a shopping list he can order from without opening a second tab to check it. Six stops come first.

1. **Claude never orders.** No cart is checked out, no account is opened, and his card or login is never asked
   for. The list is handed over and Louis buys. An order spends real money, a hard stop in `src/docs/CLAUDE.md`.
2. **Nothing from memory, and a snippet is not a reading.** A price, a stock state and what a part needs are
   read on the page itself that day, and linked (Louis, 2026-11-23: "do not guess anything"). A price in project
   memory is yesterday's and is read again. A line in a search result is only a pointer to the page.
3. **Every price says whether it holds VAT, in the shop's own words.** Shops differ (*The shops*), so two
   prices are never compared as shown. The total is in rand including VAT.
4. **A build is priced whole.** What it cannot run without is on the list: power, the cable between two parts,
   storage, the tool that programs it. A part not yet priced stays on the list as a line that says so.
5. **Fit is read at the maker's page, not the shop's.** That two parts work together (connector, voltage, what
   comes in the box) is read in the maker's documentation or data sheet, since a shop's page sells one part and
   says little about the other.
6. **The list ends with what was not priced and what was not verified.** A page that did not load, a part no
   shop had, a fit nobody confirmed. An honest gap is a result. A hidden one costs Louis a second delivery.

## The steps

1. **Read project memory** for the build, prices read before and how a shop was reached. Then say the build
   back as what it must do, in a sentence or two, and which reading of the ask you took.
2. **List the parts by what each does**, before any shop is opened: the board that thinks, what it senses with,
   what it acts through, what powers it, what joins the parts, what it is programmed with. Beside each, write
   the facts that must match: voltage, connector, pin count, size. This is a bill of materials, one line a part.
3. **Read what the parts need**, at the maker's own pages (*What makes parts fit*). Add every part this turns
   up, such as an adapter cable, to the list.
4. **Read each part's product page** at a shop (*The shops*), and take down six things: the name as shown, the
   shop's code for it, the price as shown, the words that say whether VAT is in it, the stock words as shown,
   and the link. Read the page with the web fetch tool. If a shop refuses it, say so and read that shop in the
   browser on Louis's computer when one is connected. Never work around a robot check.
5. **Read a second shop** for a part that is out of stock, and for the two or three dearest lines. One shop for
   the whole list often wins all the same, since each shop adds its own delivery.
6. **Read the delivery charge** on the shop's shipping page. Where the shop shows it only in the cart, the list
   says "delivery shown in the cart, not known", never a guess.
7. **Work out the total** (*The sums*): each line, the parts including VAT, delivery as its own line.
8. **Write the list** (*What the list holds*), run the checks, and hand it over.

## The shops

Read on 2026-12-04. A shop's rules change, so the row is a pointer to the page to read, never the answer.

| Shop | Prices as shown | Stock words | Delivery and returns, by its own pages |
|---|---|---|---|
| [PiShop](https://www.pishop.co.za/) | "Inc VAT" beside the price. Its FAQ: "all prices displayed are shown inclusive of VAT by default" | On each product page. No pre-orders, only a wishlist | Charge shown in the cart. Collection is offered. An unwanted part is returned by a request within 14 days, at the buyer's cost |
| [RS South Africa](https://za.rs-online.com/) | "(exc. VAT)" beside the price | "In Stock", "Last RS stock", "Sourced on demand", "Available on back order" | Not read |
| [Communica](https://www.communica.co.za/) | Its cart shows both, "(inc VAT)" and "(ex VAT)". A product page was not read | Not read | Courier from its Samrand branch, with branches in Pretoria and Cape Town. Charge not read |

PiShop is Raspberry Pi's approved reseller by its own page, so it is the first stop for a Pi and what plugs into
one. Another shop is found by a search that day, and is read the same way before it is trusted with a line.

## What makes parts fit

Two parts can each be right and still not work together. Read these at the maker's documentation or data sheet,
and link the page beside the part.

| Check | What goes wrong when it is skipped |
|---|---|
| The connector at both ends | Raspberry Pi's camera docs: the Zero series and the Pi 5 take a 22-pin camera cable, earlier full-size boards a 15-pin one. Which cable is in a camera's box is read on its page, never assumed |
| Voltage and logic level | A 5 V relay or sensor on a 3.3 V pin, or a board fed more than it takes |
| The power it draws, all parts together | A supply that runs the board alone and fails once a camera, a light and a speaker are on it |
| What is in the box | A board with no headers soldered, a speaker with no amplifier, a module with no programmer |
| What programs it | Some boards have no USB port of their own and need a programmer bought beside them |
| Size and mounting | A part that does not fit the housing. The sizes are `/design-a-printed-part`'s to read |

A fit that the maker's page does not settle is said to be not verified, with what would settle it: the data
sheet's page, or Louis holding the part.

## The sums

- **A price that excludes VAT** is multiplied by one plus the standard rate, and the rate is read at SARS that
  day. On 2026-12-04 its page said "currently 15%", and that a rise to 15.5% set for 1 May 2025 was reversed.
  SARS also says a vendor's "prices advertised or quoted are deemed to be inclusive of VAT", so a price with no
  words beside it is read as including it, and the list says that this was taken, not shown.
- **A line** is quantity times the price including VAT. Keep the shop's cents as shown.
- **Delivery** is its own line per shop. A total without it is called "parts only".
- **A part from overseas** is priced only when no South African shop has it. What customs charges on a small
  parcel changed in 2024 by SARS's own release, so the duty and the VAT are read at SARS that day, and the list
  says the wait and that a return is harder. It is never the default.

## A buyer's rights

Told to Louis only when it bears on the choice, such as a dear part or one that may not fit.

- **Bought online, any reason:** the Electronic Communications and Transactions Act, section 44, lets a buyer
  cancel "without reason and without penalty" within seven days of receiving the goods, and "the only charge
  that may be levied on the consumer is the direct cost of returning the goods". Goods made to order are out.
- **Faulty:** by Michalsons' reading of the Consumer Protection Act, section 56, a buyer has up to six months
  to return it, and chooses between a refund, a replacement and a repair. A change of heart is not covered.
- **The shop's own terms** may give more, and are read on its returns page.

This is what the pages say, not legal advice.

## What the list holds

In the reply, or a Claude Doc when it is longer than a screen:

1. The build in one sentence, and the date the pages were read.
2. One table per shop: the part and what it is for, its code, the quantity, the price as shown, the price
   including VAT, the stock words, the link.
3. The totals: parts including VAT, delivery, and both together when delivery is known.
4. **Not priced:** each part the build needs that has no line, and why.
5. **Not verified:** each fit, stock state or page that could not be read, and what would settle it.

## Checks

- Every line has a link to the product's own page, and the date.
- Every price says including or excluding VAT, in the shop's words or as "taken as including".
- No two prices were compared before both held VAT.
- The build would switch on with only what is on the list, or *Not priced* says what is missing.
- Each fit names the maker's page it was read on, or is under *Not verified*.
- Nothing was ordered.

## Handing it over

The reply opens with the total and what it leaves out, then the list. Save to project memory the parts and
prices with their date, the shops read and how each was reached, and what was not priced or verified, so the
next thread reads the pages again and not the whole search.

## An example

The Nagwag night camera and door unit, 2026-12-04, priced before this skill was written. Among the prices
read at PiShop that day, including VAT: a Pi Zero 2 W at R315.91, a 1-channel 5 V relay at R41.91, an 8 ohm 5 W
speaker at R79.90, a kit of ten 940 nm infrared LEDs at R30.69. The totals told to Louis were R1 672.02 for the
night camera and R1 641.33 for the door unit, and both said what they left out: a power supply, an outdoor
light and a microphone. The notes said the speaker "needs an amplifier, not priced", and that no microphone and
no audio board for a Pi Zero were found at that shop. That is stops 4 and 6 at work. What the notes do not
show is the rest of this skill: they name one shop and no delivery charge, and no maker's page for how the
camera joins the board. With the skill, those are steps 3, 5 and 6, or lines under *Not verified*.

## References

- SARS, [Value-Added Tax](https://www.sars.gov.za/types-of-tax/value-added-tax/): the standard rate, and the
  reversed rise. Its [FAQ on the rate](https://www.sars.gov.za/legal-pub-guide-faqs-vat-05-faqs-vat-increase-in-the-vat-rate-from-1-may-2025)
  (March 2025, its rate figures since reversed): advertised prices are deemed to include VAT, section 65
- SARS, [Changes to customs import system](https://www.sars.gov.za/media-release/changes-to-customs-import-system/)
  (August 2024): small parcels. What a parcel pays today was not read
- [Electronic Communications and Transactions Act, section 44](https://www.acts.co.za/electronic-communications-and-transactions-act-2002/44__cooling_off_period),
  the cooling-off period, and section 42 for what it leaves out
- Michalsons, [Returns under the Consumer Protection Act](https://www.michalsons.com/blog/returns-under-the-consumer-protection-act):
  section 56. The Act itself was not read
- PiShop's [FAQ](https://www.pishop.co.za/store/faqs), [shipping policy](https://www.pishop.co.za/store/shipping-policy)
  and [returns policy](https://www.pishop.co.za/store/returns-policy)
- Raspberry Pi, [Camera hardware](https://www.raspberrypi.com/documentation/accessories/camera.html): the two
  camera connectors and which boards have which
- `/design-a-printed-part` for what the parts go into, `/check-a-product-idea` before a product is built
