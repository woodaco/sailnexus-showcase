using SailNexus.Models.Atlas;

namespace SailNexus.Services.Atlas.SeedContent;

/// <summary>
/// Glossary-only content pack targeting the jargon a newcomer encounters
/// when browsing boat-for-sale listings: specification abbreviations,
/// performance ratios, purchase-process vocabulary, condition descriptors,
/// and listing-page shorthand. No codex entries or quizzes — every term
/// feeds the inline <c>GlossaryHighlightRenderer</c> that auto-wraps
/// unknown words on listing detail pages.
/// </summary>
public class ListingJargonGlossaryPack : IAtlasContentPack
{
    public string PackId => "90-listing-jargon";

    public IEnumerable<CodexEntry> GetEntries(
        Dictionary<string, int> pillarIds,
        Dictionary<string, int> topicIds)
    {
        yield break; // Glossary-only pack
    }

    public IEnumerable<GlossaryTerm> GetGlossaryTerms(Dictionary<string, int> pillarIds)
    {
        GlossaryTerm Term(string slug, string term, string shortDef,
            string? pron = null, GlossaryRarity rarity = GlossaryRarity.Common,
            string? pillar = null, string? linkedEntry = null, params string[] aliases)
        {
            var b = GlossaryTermBuilder.New(pillarIds)
                .Slug(slug).Term(term).ShortDef(shortDef).Rarity(rarity);
            if (pron is not null) b.Pronunciation(pron);
            if (pillar is not null) b.Pillar(pillar);
            if (linkedEntry is not null) b.LinkedEntry(linkedEntry);
            if (aliases.Length > 0) b.Aliases(aliases);
            return b.Build();
        }

        // BOAT SPECIFICATIONS (30 terms)

        yield return Term("loa", "LOA",
            "Length Overall — the total length of the boat measured from the foremost point of the bow to the aftermost point of the stern.",
            pillar: "boat-anatomy", aliases: new[] { "length overall" });

        yield return Term("lwl", "LWL",
            "Length at Waterline — the length of the hull where it sits in the water, which governs theoretical hull speed.",
            pillar: "boat-anatomy", linkedEntry: "hull-speed-formula", aliases: new[] { "length waterline", "length at waterline" });

        yield return Term("lod", "LOD",
            "Length on Deck — the length measured along the deck from bow to stern, excluding bowsprit, boomkin, or davits.",
            rarity: GlossaryRarity.Uncommon, pillar: "boat-anatomy", aliases: new[] { "length on deck" });

        yield return Term("air-draft", "Air Draft",
            "The vertical distance from the waterline to the highest point of the mast — determines bridge and marina clearance.",
            pillar: "boat-anatomy", aliases: new[] { "air draught" });

        yield return Term("dry-displacement", "Dry Displacement",
            "The weight of the boat as manufactured, before adding fuel, water, stores, or crew.",
            rarity: GlossaryRarity.Uncommon, pillar: "boat-anatomy");

        yield return Term("loaded-displacement", "Loaded Displacement",
            "The boat's total weight when fully provisioned with fuel, water, stores, and crew — what she actually weighs when sailing.",
            rarity: GlossaryRarity.Uncommon, pillar: "boat-anatomy", aliases: new[] { "sailing displacement" });

        yield return Term("half-load-displacement", "Half-Load Displacement",
            "The boat's weight with tanks and stores at 50% capacity — a common design calculation baseline.",
            rarity: GlossaryRarity.Uncommon, pillar: "boat-anatomy");

        yield return Term("ballast-ratio", "Ballast Ratio",
            "Ballast weight divided by total displacement, expressed as a percentage — higher ratios (35%–45%) mean greater stability.",
            rarity: GlossaryRarity.Uncommon, pillar: "boat-anatomy");

        yield return Term("dl-ratio", "D/L Ratio",
            "Displacement-to-Length ratio — displacement in long tons divided by (0.01 x LWL in feet) cubed. Below 200 is light, above 300 is heavy.",
            pron: "dee-to-ell ratio", rarity: GlossaryRarity.Uncommon, pillar: "boat-anatomy", linkedEntry: "displacement-vs-planing-vs-semi-displacement",
            aliases: new[] { "displacement-length ratio", "displacement to length ratio" });

        yield return Term("sa-d-ratio", "SA/D Ratio",
            "Sail Area to Displacement ratio — measures how much sail a boat carries relative to her weight. Higher means faster but more demanding to sail.",
            pron: "ess-ay-to-dee ratio", rarity: GlossaryRarity.Uncommon, pillar: "boat-anatomy",
            aliases: new[] { "sail area displacement ratio" });

        yield return Term("comfort-ratio", "Comfort Ratio",
            "Ted Brewer's motion comfort ratio — predicts how gentle or violent a boat's motion will be in a seaway. Higher numbers (above 30) mean an easier ride.",
            rarity: GlossaryRarity.Uncommon, pillar: "boat-anatomy",
            aliases: new[] { "Brewer comfort ratio", "motion comfort ratio" });

        yield return Term("capsize-screening-formula", "Capsize Screening Formula",
            "CSF — beam (feet) divided by the cube root of (displacement in pounds / 64). Below 2.0 is considered acceptable for offshore work.",
            pron: "capsize screening", rarity: GlossaryRarity.Uncommon, pillar: "boat-anatomy",
            aliases: new[] { "CSF", "capsize screening" });

        yield return Term("phrf-rating", "PHRF Rating",
            "Performance Handicap Racing Fleet — a time-on-distance handicap system used in North American sailboat racing, expressed in seconds per mile.",
            pron: "PERF", pillar: "racing", linkedEntry: "phrf-vs-irc-vs-orc", aliases: new[] { "PHRF" });

        yield return Term("irc-rating", "IRC Rating",
            "International Rating Certificate — a secret-formula handicap system widely used in European and offshore racing.",
            pron: "eye-are-see", rarity: GlossaryRarity.Uncommon, pillar: "racing", linkedEntry: "phrf-vs-irc-vs-orc",
            aliases: new[] { "IRC" });

        yield return Term("orc-rating", "ORC Rating",
            "Offshore Racing Congress — a measurement-based handicap system using a full velocity prediction program (VPP) to rate boats.",
            pron: "ork", rarity: GlossaryRarity.Uncommon, pillar: "racing", linkedEntry: "phrf-vs-irc-vs-orc",
            aliases: new[] { "ORC" });

        yield return Term("hull-speed-listing", "Hull Speed",
            "The theoretical maximum speed of a displacement hull, approximately 1.34 times the square root of the waterline length in feet.",
            pillar: "boat-anatomy", linkedEntry: "hull-speed-formula");

        yield return Term("righting-moment-listing", "Righting Moment",
            "The torque that returns a heeled boat to upright — a function of ballast, beam, and center-of-gravity height.",
            rarity: GlossaryRarity.Uncommon, pillar: "boat-anatomy", linkedEntry: "righting-moment-and-stability");

        yield return Term("avs", "AVS",
            "Angle of Vanishing Stability — the heel angle beyond which the boat will not self-right. Higher is safer; bluewater boats aim for 120 degrees or more.",
            pron: "ay-vee-ess", rarity: GlossaryRarity.Uncommon, pillar: "safety", linkedEntry: "righting-moment-and-stability",
            aliases: new[] { "angle of vanishing stability" });

        yield return Term("positive-stability-range", "Positive Stability Range",
            "The range of heel angles through which a boat's righting moment acts to return her upright — typically 0 degrees to the AVS.",
            rarity: GlossaryRarity.Rare, pillar: "boat-anatomy", linkedEntry: "righting-moment-and-stability");

        yield return Term("wetted-surface-area", "Wetted Surface Area",
            "The total hull and appendage area in contact with the water — more wetted surface means more friction drag at low speeds.",
            rarity: GlossaryRarity.Uncommon, pillar: "boat-anatomy",
            aliases: new[] { "WSA" });

        yield return Term("prismatic-coefficient", "Prismatic Coefficient",
            "A hull form ratio (Cp) that describes how displacement is distributed along the waterline length — affects wave-making resistance.",
            rarity: GlossaryRarity.Rare, pillar: "boat-anatomy",
            aliases: new[] { "Cp" });

        yield return Term("ce-category", "CE Category",
            "European Recreational Craft Directive design category: A (ocean), B (offshore), C (inshore), D (sheltered waters) — printed on every EU-sold boat's builder's plate.",
            pron: "see-ee category", pillar: "regulations",
            aliases: new[] { "CE design category", "RCD category" });

        // PURCHASE PROCESS (25 terms)

        yield return Term("marine-survey", "Marine Survey",
            "A professional inspection of a boat's hull, structure, systems, and rigging by a certified marine surveyor — the most important step before buying.",
            pillar: "regulations", aliases: new[] { "pre-purchase survey", "condition survey" });

        yield return Term("haul-out", "Haul-out",
            "Lifting a boat out of the water using a travel lift or crane so the bottom, keel, rudder, and through-hulls can be inspected.",
            pillar: "boat-systems", aliases: new[] { "haulout" });

        yield return Term("sea-trial", "Sea Trial",
            "A test sail conducted before purchase to evaluate the boat's performance under sail and power, check all systems underway, and verify handling.",
            pillar: "seamanship");

        yield return Term("yacht-broker", "Yacht Broker",
            "A licensed professional who represents buyers or sellers in boat transactions and earns a commission (typically 10%) on the sale price.",
            pillar: "regulations", aliases: new[] { "boat broker", "broker" });

        yield return Term("broker-commission", "Broker Commission",
            "The fee paid to the yacht broker at closing, typically 10% of the sale price, split between listing and selling brokers if different.",
            pillar: "regulations");

        yield return Term("listing-agreement", "Listing Agreement",
            "A contract between a boat owner and a broker granting the broker the right to market and sell the vessel for a specified period.",
            rarity: GlossaryRarity.Uncommon, pillar: "regulations");

        yield return Term("central-agency", "Central Agency",
            "An exclusive listing agreement where one broker controls the sale and coordinates with co-brokers — standard in the international yacht market.",
            rarity: GlossaryRarity.Uncommon, pillar: "regulations");

        yield return Term("open-listing", "Open Listing",
            "A non-exclusive listing where the owner may engage multiple brokers simultaneously — whoever sells the boat earns the commission.",
            rarity: GlossaryRarity.Uncommon, pillar: "regulations");

        yield return Term("offer-counter-offer", "Offer & Counter-Offer",
            "The negotiation cycle: the buyer submits a written purchase offer, the seller responds with acceptance, rejection, or a counter-offer at different terms.",
            pillar: "regulations");

        yield return Term("closing-settlement", "Closing",
            "The final step in a boat sale where title transfers, funds are released from escrow, and the buyer takes possession of the vessel.",
            pillar: "regulations", aliases: new[] { "settlement" });

        yield return Term("escrow", "Escrow",
            "A neutral third-party account that holds the buyer's deposit and purchase funds until all conditions of the sale are satisfied.",
            pillar: "regulations");

        yield return Term("bill-of-sale", "Bill of Sale",
            "The legal document that transfers ownership of a vessel from seller to buyer — required for registration in most jurisdictions.",
            pillar: "regulations");

        yield return Term("title-search", "Title Search",
            "A records check to verify a vessel is free of outstanding liens, mortgages, or encumbrances before purchase.",
            rarity: GlossaryRarity.Uncommon, pillar: "regulations");

        yield return Term("uscg-documentation", "USCG Documentation",
            "Federal vessel registration through the U.S. Coast Guard — required for commercial use and preferred for vessels with marine mortgages. Provides a federal title.",
            pron: "coast guard documentation", pillar: "regulations",
            aliases: new[] { "federal documentation", "documented vessel" });

        yield return Term("state-registration", "State Registration",
            "Registering a vessel with a U.S. state, which issues a registration number and decal — the alternative to USCG documentation for recreational boats.",
            pillar: "regulations");

        yield return Term("hin", "HIN",
            "Hull Identification Number — a 12-character serial number permanently affixed to the hull, required on all boats built after 1972 in the U.S.",
            pron: "hin", pillar: "regulations", aliases: new[] { "hull identification number" });

        yield return Term("marine-lien", "Marine Lien",
            "A legal claim against a vessel for unpaid debts — repair bills, marina fees, crew wages, or salvage — that travels with the boat, not the owner.",
            pillar: "regulations", aliases: new[] { "maritime lien" });

        yield return Term("marine-mortgage", "Marine Mortgage",
            "A loan secured by the vessel itself, recorded against the ship's title — similar to a home mortgage but governed by maritime law.",
            pillar: "regulations", aliases: new[] { "boat loan", "vessel mortgage" });

        yield return Term("marine-financing", "Marine Financing",
            "Specialized lending for boat purchases, typically requiring 10-20% down with terms of 10-20 years. Rates and terms differ from conventional loans.",
            pillar: "regulations");

        yield return Term("insurance-survey", "Insurance Survey",
            "A survey requested by the insurance company to assess the vessel's condition and value before issuing or renewing a marine insurance policy.",
            rarity: GlossaryRarity.Uncommon, pillar: "regulations");

        yield return Term("out-of-water-survey", "Out-of-Water Survey",
            "Inspection performed with the boat hauled out, focusing on the hull bottom, keel attachment, rudder, propeller, and below-waterline fittings.",
            rarity: GlossaryRarity.Uncommon, pillar: "regulations",
            aliases: new[] { "bottom survey" });

        yield return Term("running-survey", "Running Survey",
            "An operational check of the boat's engine, electrical, plumbing, and sailing systems while underway — often performed as part of or after the sea trial.",
            rarity: GlossaryRarity.Uncommon, pillar: "boat-systems",
            aliases: new[] { "systems survey" });

        yield return Term("good-faith-deposit", "Good-Faith Deposit",
            "A deposit (typically 10% of the offered price) placed in escrow when a purchase offer is accepted, demonstrating the buyer's serious intent.",
            pillar: "regulations", aliases: new[] { "earnest money", "deposit" });

        // CONDITION & DESCRIPTION TERMS (20 terms)

        yield return Term("bristol-condition", "Bristol Condition",
            "A boat in flawless, museum-quality condition — the highest praise in the used-boat market. Named for the shipbuilding tradition of Bristol, England.",
            rarity: GlossaryRarity.Uncommon, pillar: "boat-systems",
            aliases: new[] { "Bristol", "Bristol fashion" });

        yield return Term("turn-key", "Turn-Key",
            "A boat that is fully equipped, commissioned, and ready to sail away on purchase day with no additional work or outfitting required.",
            pillar: "boat-systems", aliases: new[] { "turnkey", "sail-away" });

        yield return Term("project-boat", "Project Boat",
            "A vessel needing significant structural, mechanical, or cosmetic work before she is seaworthy — priced accordingly and not for the inexperienced.",
            pillar: "boat-systems");

        yield return Term("needs-tlc", "Needs TLC",
            "Listing shorthand for a boat requiring cosmetic or light maintenance work — a euphemism that can range from minor to major depending on the seller.",
            pillar: "boat-systems", aliases: new[] { "tender loving care" });

        yield return Term("survey-condition-grades", "Survey Condition Grades",
            "Marine surveyors rate individual systems as Fair, Good, or Excellent — Fair means functional but worn, Good means sound, Excellent means like-new.",
            rarity: GlossaryRarity.Uncommon, pillar: "regulations");

        yield return Term("bottom-paint", "Bottom Paint",
            "Anti-fouling coating applied below the waterline to prevent marine growth (barnacles, algae, worms) from attaching to the hull.",
            pillar: "boat-systems", linkedEntry: "anti-fouling-paint-and-osmosis", aliases: new[] { "anti-fouling", "antifouling" });

        yield return Term("hull-blisters", "Hull Blisters",
            "Dome-shaped bubbles in fiberglass gelcoat caused by osmotic water absorption — a common defect that ranges from cosmetic to structurally concerning.",
            pillar: "boat-systems", linkedEntry: "anti-fouling-paint-and-osmosis", aliases: new[] { "osmotic blisters", "osmosis" });

        yield return Term("gelcoat", "Gelcoat",
            "The smooth, pigmented resin outer layer of a fiberglass hull that provides waterproofing and UV protection — the boat's 'skin'.",
            pron: "JEL-coat", pillar: "boat-anatomy", linkedEntry: "hull-materials-fiberglass-vs-steel-vs-aluminum-vs-wood");

        yield return Term("brightwork", "Brightwork",
            "Varnished or oiled exterior wood trim on a boat — teak handrails, coamings, and hatches that require regular maintenance to look their best.",
            pillar: "boat-systems");

        yield return Term("canvas-covers", "Canvas",
            "The collective term for fabric components: cockpit dodger, bimini top, sail covers, enclosures, and weather cloths.",
            pillar: "boat-systems");

        yield return Term("dodger", "Dodger",
            "A rigid or semi-rigid fabric-and-frame windshield over the companionway that protects the cockpit crew from spray and wind.",
            pillar: "boat-anatomy", aliases: new[] { "spray hood" });

        yield return Term("bimini", "Bimini",
            "A collapsible fabric sunshade mounted on a frame over the cockpit — named after the Bahamas island where sun protection is essential.",
            pillar: "boat-anatomy", aliases: new[] { "bimini top" });

        yield return Term("cockpit-enclosure", "Cockpit Enclosure",
            "A full set of canvas and clear vinyl panels that close off the cockpit from wind and rain, creating a sheltered outdoor living space.",
            pillar: "boat-anatomy", aliases: new[] { "full enclosure" });

        yield return Term("windlass", "Windlass",
            "A powered or manual winch mounted on the foredeck for deploying and retrieving the anchor and chain — essential on boats over 30 feet.",
            pillar: "boat-systems", aliases: new[] { "anchor windlass" });

        yield return Term("davits", "Davits",
            "Crane-like arms mounted at the stern for hoisting and storing a dinghy, outboard motor, or liferaft above the waterline.",
            pron: "DAV-its", pillar: "boat-anatomy");

        yield return Term("stern-arch", "Stern Arch",
            "A stainless steel or aluminum frame across the stern that supports solar panels, radar, antennas, a dinghy, or davits.",
            pillar: "boat-anatomy", aliases: new[] { "radar arch", "arch" });

        // LISTING JARGON (15 terms)

        yield return Term("asking-price", "Asking Price",
            "The seller's listed price — a starting point for negotiation, not necessarily the final sale price or surveyed market value.",
            pillar: "regulations");

        yield return Term("price-reduction", "Price Reduction",
            "A public lowering of the asking price, often signaling a motivated seller or a boat that has been on the market for a while.",
            pillar: "regulations", aliases: new[] { "reduced" });

        yield return Term("motivated-seller", "Motivated Seller",
            "Listing code indicating the owner is eager to sell quickly — usually due to financial pressure, health, relocation, or a new boat purchase.",
            pillar: "regulations");

        yield return Term("slip", "Slip",
            "A marina berth where a boat is docked between finger piers — rented monthly or annually and often transferable with a boat sale.",
            pillar: "seamanship", aliases: new[] { "marina berth", "berth" });

        yield return Term("mooring-permanent", "Mooring",
            "A permanent anchor with a heavy chain and pickup buoy where a boat is secured in a harbor — accessed by dinghy.",
            pillar: "seamanship", aliases: new[] { "mooring ball", "mooring buoy" });

        yield return Term("liveaboard", "Liveaboard",
            "Using a boat as a primary residence while docked or moored — requires specific marina permits and insurance in most locations.",
            pillar: "regulations", aliases: new[] { "live-aboard" });

        yield return Term("fractional-ownership", "Fractional Ownership",
            "A shared ownership model where multiple parties each hold a legal fraction of a vessel and divide usage time proportionally.",
            rarity: GlossaryRarity.Uncommon, pillar: "regulations");

        yield return Term("charter-management", "Charter Management",
            "A program where the owner's boat is chartered out by a management company when not in personal use, generating income to offset costs.",
            rarity: GlossaryRarity.Uncommon, pillar: "regulations");

        yield return Term("tax-documentation", "Tax Documentation",
            "Registering a vessel under USCG documentation for tax advantages — documented vessels may qualify for state sales tax exemptions in certain jurisdictions.",
            rarity: GlossaryRarity.Uncommon, pillar: "regulations");

        yield return Term("foreign-flagged", "Foreign-Flagged Vessel",
            "A boat registered in a country other than where she is being sold or kept — introduces customs, duty, and importation considerations.",
            rarity: GlossaryRarity.Uncommon, pillar: "regulations",
            aliases: new[] { "foreign flag", "flag of convenience" });

        yield return Term("decommissioned", "Decommissioned",
            "A boat that has been winterized and shut down with systems drained, batteries disconnected, and sails removed — requires recommissioning before use.",
            pillar: "boat-systems");

        yield return Term("stored-ashore", "Stored Ashore",
            "A boat hauled out and placed on jackstands or a cradle in a boatyard for winter storage or extended periods out of the water.",
            pillar: "boat-systems", aliases: new[] { "on the hard", "winterized" });

        yield return Term("launch-date", "Launch Date",
            "The date a stored boat is scheduled to be put back in the water — important for scheduling surveys and sea trials.",
            pillar: "boat-systems");

        yield return Term("year-model-vs-year-built", "Year Model vs Year Built",
            "Model year is the manufacturer's marketing designation; year built is when the hull was completed — they can differ by a year or more.",
            rarity: GlossaryRarity.Uncommon, pillar: "regulations");

        yield return Term("refit", "Refit",
            "A major renovation or upgrade of a boat's systems, structure, or interior — can range from new electronics to a full hull-to-mast rebuild.",
            pillar: "boat-systems");

        yield return Term("surveyed-value", "Surveyed Value",
            "The fair market value assigned by a marine surveyor based on the boat's condition, equipment, and comparable sales — used for insurance and financing.",
            pillar: "regulations");

        // PERFORMANCE DESCRIPTORS (10 terms)

        yield return Term("bluewater-capable", "Bluewater Capable",
            "A boat designed and built to cross oceans safely — heavy displacement, deep keel, high AVS, robust rigging, and self-sufficient systems.",
            pillar: "passage-making", linkedEntry: "bluewater-design-characteristics", aliases: new[] { "bluewater", "ocean-capable" });

        yield return Term("coastal-cruiser", "Coastal Cruiser",
            "A boat designed for day sails and weekend trips in protected or semi-protected waters — comfortable but not built for open-ocean passages.",
            pillar: "boat-anatomy");

        yield return Term("racer-cruiser", "Racer-Cruiser",
            "A boat that balances competitive sailing performance with enough interior comfort and systems for weekend or vacation cruising.",
            pillar: "boat-anatomy", aliases: new[] { "cruiser-racer" });

        yield return Term("daysailer", "Daysailer",
            "A boat designed for afternoon sailing without overnight accommodations — typically under 25 feet with an open cockpit and minimal cabin.",
            pillar: "boat-anatomy", aliases: new[] { "day sailer" });

        yield return Term("weekender", "Weekender",
            "A small cruiser (typically 22-30 feet) with basic overnight accommodations — a berth, head, and simple galley for weekend trips.",
            pillar: "boat-anatomy");

        yield return Term("passagemaker", "Passagemaker",
            "A boat optimized for long-distance voyaging: heavy, seakindly, with large tankage, robust ground tackle, and self-steering capability.",
            pillar: "passage-making", linkedEntry: "bluewater-design-characteristics", aliases: new[] { "long-distance cruiser" });

        yield return Term("club-racer", "Club Racer",
            "A boat used primarily for local yacht club racing — competitive enough to be fun but not an extreme stripped-out racing machine.",
            pillar: "racing");

        yield return Term("performance-cruiser", "Performance Cruiser",
            "A cruising boat with above-average speed and sailing characteristics — faster than a traditional cruiser while retaining livability below decks.",
            pillar: "boat-anatomy");

        yield return Term("pocket-cruiser", "Pocket Cruiser",
            "A small boat (typically under 28 feet) fully equipped for extended cruising — proves that bluewater capability is not limited to large yachts.",
            pillar: "boat-anatomy", aliases: new[] { "small cruiser" });

        yield return Term("motorsailer", "Motorsailer",
            "A hybrid vessel with a powerful engine and reduced sail plan, designed to motor efficiently in calms while still sailing in favorable conditions.",
            pillar: "boat-anatomy", linkedEntry: "displacement-vs-planing-vs-semi-displacement", aliases: new[] { "motor sailer", "motor-sailer" });
    }

    public IEnumerable<QuizSeedStub> GetQuizzes()
    {
        yield break;
    }
}
