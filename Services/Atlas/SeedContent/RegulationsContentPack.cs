using SailNexus.Models.Atlas;

namespace SailNexus.Services.Atlas.SeedContent;

/// <summary>
/// Regulations and Certifications content pack — licensing systems,
/// international certificates, commercial qualifications, flag state
/// registration, and marine insurance.
///
/// Pillar coverage:
///   regulations (licensing-and-certifications, flag-state-and-insurance) — 7 entries
///
/// Total: 7 entries + 30 glossary terms.
///
/// Sources include the US Coast Guard National Maritime Center, the Royal
/// Yachting Association, the American Sailing Association, the International
/// Maritime Organization, and Lloyd's of London.
/// </summary>
public class RegulationsContentPack : IAtlasContentPack
{
    public string PackId => "80-regulations";

    public IEnumerable<CodexEntry> GetEntries(
        Dictionary<string, int> pillarIds,
        Dictionary<string, int> topicIds)
    {
        CodexEntryBuilder R(string topic) =>
            CodexEntryBuilder.For(pillarIds, topicIds, "regulations", topic);

        //  LICENSING & CERTIFICATIONS

        yield return R("licensing-and-certifications")
            .Slug("uscg-licensing-oupv-master")
            .Title("USCG Licensing: OUPV and Master")
            .Subtitle("The US Coast Guard credentialing system from Six-Pack to 100-ton Master")
            .Summary("The United States Coast Guard issues Merchant Mariner Credentials (MMCs) to professional mariners. The two licenses most relevant to the sailing world are the OUPV (Operator of Uninspected Passenger Vessels, commonly called the Six-Pack) and the Master of vessels up to 100 gross tons. Both require documented sea time, a physical examination, drug testing, and passing a written examination.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Tags("regulations", "uscg", "licensing", "oupv", "master", "professional")
            .Related("rya-competent-crew-to-yachtmaster", "asa-certification-levels", "stcw-commercial-requirements")
            .Citation("US Coast Guard National Maritime Center", "USCG", null, "https://www.dco.uscg.mil/nmc/")
            .Citation("46 CFR Part 10 — Merchant Mariner Credentials", "US Code of Federal Regulations", null)
            .Body(
@"## The credential system

The US Coast Guard does not regulate recreational sailing — any person may operate a recreational vessel of any size without a license. But the moment a vessel carries passengers for hire, the operator must hold a Merchant Mariner Credential (MMC) with the appropriate endorsement. The two entry-level endorsements for the sailing industry are the OUPV and the Master.

## OUPV — the Six-Pack

The OUPV license authorizes the holder to carry up to six passengers for hire on an uninspected vessel. It is the standard license for day charter captains, sailing instructors working on boats carrying paying students, and small-vessel delivery skippers. The requirements are:

- **Sea time**: 360 days of documented experience, of which at least 90 must be in the last three years. At least 90 days must be on ocean or near-coastal waters (depending on the route desired).
- **Physical exam**: A CG-719K physical examination by an approved physician.
- **Drug testing**: An approved drug test through a DOT-approved laboratory.
- **Written exam**: A Coast Guard-administered exam covering rules of the road (COLREGS and Inland), navigation, seamanship, safety, and deck general.
- **Background check**: A Transportation Worker Identification Credential (TWIC) is required.

The exam is challenging — it covers 14 subject areas and the pass rate for first-time takers is roughly 70%. Many candidates attend a USCG-approved preparatory course, which can substitute for a portion of the sea-time requirement.

## Master up to 100 GRT

The 100-ton Master license authorizes the holder to command inspected and uninspected vessels up to 100 gross register tons carrying passengers for hire. This covers most charter catamarans, large sailing yachts offering crewed charters, and small commercial sailing vessels. The requirements are more demanding than the OUPV:

- **Sea time**: 720 days total, with at least 360 on vessels of appropriate tonnage.
- **Exam**: A significantly longer written examination with additional subjects including ship construction, stability, and damage control.
- **All OUPV requirements** (physical, drug test, TWIC) also apply.

## Route endorsements

Both licenses carry route endorsements that define the geographic scope of operation:
- **Inland**: Rivers, lakes, bays, sounds — no ocean.
- **Near Coastal**: Up to 200 miles offshore.
- **Oceans (Unlimited)**: Any waters worldwide.

Each upgrade requires additional sea time in the relevant waters and may require additional exam modules.

## Renewal

MMCs are valid for five years and require renewal through the National Maritime Center. Renewal requires a new physical exam, continued drug testing compliance, and evidence of recent sea service or completion of a refresher course.

## Practical reality

In the American charter industry, the OUPV is the minimum credential for operating a day charter. Bareboat charter companies do not require their clients to hold a USCG license, but crewed charter operators must have appropriately licensed captains. Many sailing schools require their instructors to hold an OUPV as a condition of employment, even when teaching on boats that technically fall below the regulatory threshold.")
            .Build();

        yield return R("licensing-and-certifications")
            .Slug("rya-competent-crew-to-yachtmaster")
            .Title("RYA: Competent Crew to Yachtmaster Ocean")
            .Subtitle("The British progression from first-timer to professional skipper")
            .Summary("The Royal Yachting Association (RYA) operates the most widely recognized sailing certification system outside the United States. The progression runs from Competent Crew (absolute beginner) through Day Skipper, Coastal Skipper, Yachtmaster Coastal, Yachtmaster Offshore, and finally Yachtmaster Ocean — a certificate that qualifies the holder to skipper a yacht anywhere in the world.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Tags("regulations", "rya", "licensing", "yachtmaster", "uk", "professional")
            .Related("uscg-licensing-oupv-master", "asa-certification-levels", "international-certificate-competence")
            .Citation("RYA Training Scheme Logbook", "Royal Yachting Association", 2023)
            .Citation("RYA Yachtmaster Scheme", "RYA", null, "https://www.rya.org.uk/training/schemes/yachtmaster")
            .Body(
@"## The RYA system

The RYA scheme is a structured progression from beginner to professional. Unlike the USCG system, which is purely regulatory (you need a license to carry passengers for hire), the RYA system combines education, certification, and professional licensing. The certificates are recognized by the UK Maritime and Coastguard Agency (MCA), by many Commonwealth countries, and — through the International Certificate of Competence — by most European nations.

## The progression

**Competent Crew** — A five-day practical course teaching the basics of sailing as a crew member: sail handling, helming, rope work, and safety. No prior experience required. This is the entry point for anyone who has never sailed.

**Day Skipper** — Theory and practical courses teaching the skills needed to skipper a yacht in familiar waters by day. Theory covers navigation, meteorology, piloting, and passage planning. The practical course is five days on the water, assessed continuously. Day Skipper is the minimum qualification most charter companies accept for bareboat hire.

**Coastal Skipper** — Theory and practical courses for skippers operating in tidal coastal waters by day and night. The theory is substantially more demanding than Day Skipper, covering advanced navigation, meteorology, and passage planning. The practical is five days with night sailing and pilotage.

**Yachtmaster Coastal** — An examined certificate assessed by an independent RYA examiner during a single day- and night-time practical examination. The candidate must demonstrate the ability to skipper a yacht safely in tidal coastal waters. Prerequisites include 800 miles, 30 days, and 2 days as skipper, plus 12 night hours.

**Yachtmaster Offshore** — The flagship certificate. An examined certificate requiring 2,500 miles, 50 days, 5 passages over 60 miles (two as skipper), with half of the qualifying miles in tidal waters. The examination is conducted over approximately 10-12 hours, including a night passage, and tests navigation, pilotage, seamanship, boat handling, meteorology, safety procedures, and the candidate's overall competence as skipper. Yachtmaster Offshore is the international gold standard for yacht skippering qualifications.

**Yachtmaster Ocean** — An additional oral examination and celestial navigation assessment for skippers intending to make ocean passages. The candidate must have completed an ocean passage of at least 600 miles, acting as skipper or mate, including celestial navigation. The exam is an oral assessment of ocean passage planning, celestial navigation theory and practice, and world weather systems.

## The commercial endorsement

Any Yachtmaster certificate can be commercially endorsed by the MCA, allowing the holder to work as a professional skipper or instructor. The commercial endorsement requires a valid ENG1 medical, an STCW basic safety training certificate, a Professional Practices and Responsibilities (PPR) course, and a Sea Survival certificate.

## International recognition

The RYA Yachtmaster Offshore with commercial endorsement is the most widely recognized professional yacht qualification in the world. It is accepted by charter companies, yacht management firms, and maritime authorities across Europe, the Caribbean, Australia, New Zealand, and Southeast Asia. For many professional yacht crew, the Yachtmaster Offshore is the essential career credential.")
            .Build();

        yield return R("licensing-and-certifications")
            .Slug("asa-certification-levels")
            .Title("ASA Certification Levels")
            .Subtitle("ASA 101 through 118 — the American recreational standard")
            .Summary("The American Sailing Association (ASA) operates the largest recreational sailing certification program in the United States. The system runs from ASA 101 (Basic Keelboat Sailing) through ASA 118 (Advanced Heavy Weather), with each level building on the previous. ASA certifications are widely accepted by charter companies in the US and Caribbean for bareboat hire.")
            .Tier(CodexDifficultyTier.Deckhand)
            .Minutes(6)
            .Tags("regulations", "asa", "certification", "recreational", "usa")
            .Related("rya-competent-crew-to-yachtmaster", "uscg-licensing-oupv-master", "international-certificate-competence")
            .Citation("ASA Certification Standards", "American Sailing Association", null, "https://asa.com/certifications/")
            .Body(
@"## The system

The ASA is not a government regulatory body — it is a private membership organization that sets educational standards for recreational sailing schools. ASA certifications are voluntary, not legally required to operate a recreational sailboat. However, they have become the de facto standard that bareboat charter companies in the US and Caribbean use to evaluate a charterer's competence.

## The levels

**ASA 101 — Basic Keelboat Sailing**: The entry-level course. Students learn to sail a 20-26 foot keelboat: points of sail, tacking, gybing, basic knots, right-of-way rules, and docking. Two to three days on the water.

**ASA 103 — Basic Coastal Cruising**: Sailing and living aboard a 25-35 foot auxiliary sailboat in moderate conditions. Covers anchoring, man-overboard recovery, basic navigation, and overnight stays aboard.

**ASA 104 — Bareboat Cruising**: The key bareboat charter qualification. Students learn to charter and cruise a 30-45 foot sailboat: provisioning, passage planning, navigation in unfamiliar waters, systems management, and crew management. Most Caribbean charter companies require ASA 104 (or equivalent) for bareboat hire.

**ASA 105 — Coastal Navigation**: A classroom course covering chart reading, dead reckoning, piloting, tides and currents, and electronic navigation. No on-water component.

**ASA 106 — Advanced Coastal Cruising**: Sailing a 30-50 foot auxiliary sailboat in challenging conditions: night sailing, heavy weather, crew overboard, and advanced navigation.

**ASA 108 — Offshore Passage-Making**: Open-ocean sailing: watch systems, weather routing, heavy weather tactics, emergency procedures, and celestial navigation. This is the bluewater qualifier.

**ASA 114 — Cruising Catamaran**: Handling and cruising a sailing catamaran, covering the specific differences in sail trim, docking, anchoring, and passage-making on multihulls.

**ASA 118 — Advanced Heavy Weather**: Storm tactics, survival conditions, crew management in emergencies, and boat preparation for extreme weather.

## Charter acceptance

The practical value of ASA certification for most recreational sailors is charter access. Charter companies worldwide use a 'sailing resume' to evaluate charterers, and ASA certifications provide a standardized framework. ASA 101 + 103 + 104 is the combination most charter companies require for a bareboat in the Virgin Islands or Greece. ASA 106 may be required for longer passages or more challenging cruising grounds.

## Comparison with RYA

ASA and RYA are roughly equivalent in scope but different in structure. ASA 104 is approximately equivalent to RYA Day Skipper. ASA 106 maps roughly to RYA Coastal Skipper. ASA 108 is similar to RYA Yachtmaster Offshore in scope, though the RYA examination is generally considered more rigorous. In practice, charter companies accept both, and many sailors hold certifications from both organizations.")
            .Build();

        yield return R("licensing-and-certifications")
            .Slug("international-certificate-competence")
            .Title("The International Certificate of Competence (ICC)")
            .Subtitle("Who needs it, where it works, and how to get it")
            .Summary("The International Certificate of Competence (ICC) is a document recognized under United Nations Economic Commission for Europe (UNECE) Resolution 40, confirming that the holder is competent to operate a pleasure craft. It is required or recommended for recreational boaters in most European countries, particularly for chartering in the Mediterranean.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(6)
            .Tags("regulations", "icc", "certification", "international", "europe")
            .Related("rya-competent-crew-to-yachtmaster", "asa-certification-levels")
            .Citation("UNECE Resolution No. 40", "United Nations Economic Commission for Europe", 1998)
            .Citation("RYA ICC Information", "Royal Yachting Association", null, "https://www.rya.org.uk/training/certificates-of-competence/icc")
            .Body(
@"## What is the ICC

The International Certificate of Competence is not a license — it is a certificate confirming that the holder has demonstrated competence to operate a recreational vessel. It was created under UNECE Resolution 40 (1998) to facilitate the movement of pleasure craft across international borders by providing a standardized proof of competence that member states could accept in lieu of their own national certificates.

## Who needs it

The ICC is required or strongly recommended in most European countries. Greece, Croatia, Italy, Spain, and France all require proof of competence for recreational boaters, and the ICC satisfies this requirement. In practice, charter companies in the Mediterranean routinely ask for an ICC (or an RYA Day Skipper or equivalent) before releasing a bareboat.

The United States does not issue ICCs directly — the US is not a signatory to Resolution 40. However, American sailors can obtain an ICC through the RYA by passing a practical test at an RYA-recognized center (several operate in the US). Alternatively, some countries accept a USCG license or ASA certifications in lieu of an ICC, but this is not guaranteed.

## How to get it

**For RYA certificate holders**: If you hold RYA Day Skipper practical (or higher), you can apply for an ICC directly from the RYA without further examination. The ICC is issued based on your existing qualification.

**For non-RYA certificate holders**: You must pass an ICC practical test at an RYA-recognized center. The test assesses basic boat handling, navigation, rules of the road, and safety knowledge. It can be taken for sail, power, or both, and for inland or coastal waters.

**For US-based sailors**: Several RYA training centers in the US (Florida, Annapolis, San Francisco) offer ICC tests. The cost is typically $200-400 including the test and certificate issuance.

## Scope

The ICC can be endorsed for:
- **Sail** and/or **power**
- **Inland** and/or **coastal** waters

Most Mediterranean charterers need the coastal sail endorsement. The ICC does not expire but may need to be renewed if your underlying qualification lapses.

## Limitations

The ICC is not recognized worldwide — it is primarily a European document. It is not accepted in Australia, which has its own state-based licensing, or in countries that require their own national certificate. It is not a professional qualification — it does not authorize you to carry passengers for hire. And it is only as widely accepted as the local authorities choose to make it: some Mediterranean marinas never ask for it; others will not allow you to leave the dock without it.

## Practical advice

If you plan to charter in Europe, get an ICC before you go. It is the single piece of paper most likely to be requested, and the absence of one can delay or prevent a charter. The RYA ICC is the most widely recognized version — even in countries that are not UNECE signatories, charter companies recognize the RYA seal.")
            .Build();

        yield return R("licensing-and-certifications")
            .Slug("stcw-commercial-requirements")
            .Title("STCW: Standards of Training, Certification and Watchkeeping")
            .Subtitle("The international framework for professional seafarer qualifications")
            .Summary("The International Convention on Standards of Training, Certification and Watchkeeping for Seafarers (STCW), adopted by the International Maritime Organization in 1978 and substantially revised in 1995 and 2010, sets the global minimum training and certification standards for professional seafarers. For the sailing world, STCW basic safety training is the gateway to commercial yacht work.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(7)
            .Tags("regulations", "stcw", "imo", "commercial", "professional", "safety")
            .Related("uscg-licensing-oupv-master", "rya-competent-crew-to-yachtmaster")
            .Citation("STCW Convention and Code", "International Maritime Organization", 2010, "https://www.imo.org/en/OurWork/HumanElement/Pages/STCW-Convention.aspx")
            .Body(
@"## The convention

STCW is an international treaty administered by the International Maritime Organization (IMO). It applies to seafarers serving on seagoing ships of 500 gross tonnage or more, but its basic safety training requirements have been adopted by most flag states as the minimum standard for all commercial vessel crew, including those on yachts. As of 2025, STCW has been ratified by over 160 countries, covering more than 99% of the world's merchant shipping tonnage.

## STCW basic safety training

For sailing professionals, the most important STCW module is Basic Safety Training (BST), which comprises four elements:

**Personal Survival Techniques (PST)**: Abandoning ship, survival in the water, use of personal flotation devices, liferaft boarding and operation, hypothermia prevention, and signaling.

**Fire Prevention and Fire Fighting (FPFF)**: Types of fire, fire extinguishers, hose handling, breathing apparatus, and shipboard fire drills.

**Elementary First Aid (EFA)**: CPR, wound management, fracture immobilization, hypothermia treatment, and the use of onboard medical supplies.

**Personal Safety and Social Responsibilities (PSSR)**: Shipboard emergency procedures, pollution prevention, safe working practices, and interpersonal communication.

The full BST course takes approximately five days and is offered by approved training centers worldwide. The certificate must be refreshed every five years.

## STCW for yacht crew

In the superyacht and large charter yacht industry, STCW basic safety training is the minimum qualification for all crew. Flag states that register large yachts — notably the Cayman Islands, Marshall Islands, and the UK Red Ensign Group — require all crew on commercially operated yachts over 24 meters to hold valid STCW BST certificates.

For yacht officers (captains and mates), additional STCW modules may be required depending on the size of the vessel and the flag state:
- **STCW II/1 (Officer in Charge of a Navigational Watch)**: Required for mates on vessels over 500 GT.
- **STCW II/2 (Master)**: Required for captains of vessels over 500 GT.
- **STCW Proficiency in Survival Craft (PSC)**: Required for officers responsible for liferaft deployment.

## The MCA and the Large Yacht Code

In the UK system, the Maritime and Coastguard Agency (MCA) administers the Large Commercial Yacht Code (LY3), which specifies the qualifications required for crew on commercial yachts registered under the Red Ensign. An RYA Yachtmaster Offshore with commercial endorsement, combined with STCW BST, is the minimum qualification for a professional yacht skipper under LY3.

## Practical implications for sailors

If you want to work professionally on boats — as charter crew, delivery crew, sailing instructor on a commercial vessel, or superyacht crew — you will need STCW basic safety training. The course costs approximately $800-1,500 depending on the training center and location. It is the single most important professional qualification in the maritime industry after the relevant license or certificate of competence.

## STCW Manila Amendments

The 2010 Manila Amendments updated STCW to address modern challenges: electronic navigation, security awareness, and the mandatory refresher training cycle. All STCW certificates issued after 2017 comply with the Manila Amendments. Certificates issued before 2017 required revalidation by January 1, 2017, and many seafarers had to retake portions of their training.")
            .Build();

        //  FLAG STATE & INSURANCE

        yield return R("flag-state-and-insurance")
            .Slug("flag-state-registration")
            .Title("Flag State Registration")
            .Subtitle("US documentation, the Red Ensign, and flags of convenience")
            .Summary("Every vessel that sails internationally must be registered with a flag state — the country whose flag it flies and whose maritime laws govern it. For cruising sailors, the choice of flag state determines the applicable safety regulations, the tax regime, the documentation requirements, and the flag that hangs from the stern.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Tags("regulations", "flag-state", "registration", "documentation", "international")
            .Related("marine-insurance-categories", "stcw-commercial-requirements")
            .Citation("International Maritime Organization Flag State Implementation", "IMO", null, "https://www.imo.org/en/OurWork/IIIS/Pages/FlagStateImplementation.aspx")
            .Citation("USCG National Vessel Documentation Center", "USCG", null, "https://www.dco.uscg.mil/nvdc/")
            .Body(
@"## What is a flag state

When a vessel is registered in a country, it flies that country's flag and is subject to that country's maritime laws. The flag state is responsible for ensuring the vessel complies with international safety conventions (SOLAS, MARPOL, STCW), for issuing the appropriate certificates, and for investigating incidents involving the vessel. For recreational yachts, flag state registration also determines the vessel's 'nationality' for customs purposes — a US-documented yacht clears customs as an American vessel; a UK-registered yacht clears as British.

## US documentation

In the United States, recreational vessels can be either state-registered (with the state where the owner lives) or federally documented (through the USCG National Vessel Documentation Center). Federal documentation is required for vessels over 5 net tons engaged in coastwise trade or fisheries, and optional for recreational vessels.

Federal documentation provides a Certificate of Documentation (COD) that is recognized internationally as proof of nationality and ownership. It is preferred by most cruising sailors who intend to sail internationally, because foreign customs officials are more familiar with the COD than with individual state registrations. Documentation requires proof of US citizenship ownership and a measurement of the vessel by a certified marine surveyor.

## The British Red Ensign

The United Kingdom and its Crown Dependencies and Overseas Territories (including the Cayman Islands, Bermuda, Gibraltar, and the British Virgin Islands) maintain separate ship registries under the Red Ensign Group. Each registry operates under the oversight of the UK Maritime and Coastguard Agency (MCA). The Cayman Islands and Bermuda registries are particularly popular for large commercial yachts because of their favorable tax regimes and well-established regulatory frameworks.

## Flags of convenience

A flag of convenience (FOC) is the registration of a vessel in a country other than the owner's nationality, typically to take advantage of lower registration fees, reduced regulation, or favorable tax treatment. The most common FOC registries for yachts are Panama, the Marshall Islands, and the Cayman Islands.

For commercial yachts, Panama and the Marshall Islands offer straightforward registration, competitive fees, and acceptance by most port states. For recreational cruisers, the decision to flag under a FOC involves trade-offs: lower fees and less bureaucracy, but potentially less consular support in foreign ports and, in some countries, additional scrutiny from customs officials who associate FOC registration with tax avoidance.

## Deletion and re-registration

Changing a vessel's flag state requires deletion from the old registry and registration in the new one. This process can take weeks or months and must be carefully timed — a vessel without valid registration is a vessel without nationality, which creates problems at every port of entry. Most cruisers handle re-registration through a specialized maritime attorney or ship registration agent.

## Practical advice for cruisers

For US citizens cruising internationally on a vessel they own, USCG federal documentation is almost always the best choice: it is internationally recognized, it proves US nationality, and it gives the vessel access to US consular assistance worldwide. For non-US citizens, or for commercial yachts, the choice is more complex and depends on the owner's nationality, the vessel's intended cruising area, the tax implications, and the regulatory requirements of the flag state.")
            .Build();

        yield return R("flag-state-and-insurance")
            .Slug("marine-insurance-categories")
            .Title("Marine Insurance Categories")
            .Subtitle("Agreed value, actual cash value, named perils, all-risk, P&I, and navigational limits")
            .Summary("Marine insurance for yachts is a specialized field with its own terminology, policy structures, and exclusions. Understanding the difference between agreed value and actual cash value, between named perils and all-risk coverage, and between hull insurance and P&I (Protection and Indemnity) is essential for any boat owner — and critical for anyone planning to cross an ocean.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Tags("regulations", "insurance", "marine-insurance", "p-and-i", "financial")
            .Related("flag-state-registration")
            .Citation("Pantaenius Yacht Insurance", "Pantaenius", null, "https://www.pantaenius.com")
            .Citation("Marine Insurance: Principles and Basic Practice", "John Dunt", 2015)
            .Body(
@"## Why marine insurance is different

Marine insurance is the oldest form of insurance in the world — Lloyd's of London began as a coffee house where ship owners met underwriters in the 17th century. Yacht insurance inherits that tradition: the policies use maritime legal terminology, the coverage structures differ from home or auto insurance, and the claims process assumes a level of nautical knowledge that can surprise first-time boat owners.

## Hull insurance

Hull insurance covers physical damage to the vessel itself — the hull, machinery, sails, rigging, electronics, and permanently installed equipment. The two key valuation methods are:

**Agreed value**: The insurer and the owner agree on the vessel's value at the time the policy is written. In the event of a total loss, the insurer pays the agreed value regardless of the vessel's market value at the time of the loss. This is the standard for most yacht policies and is strongly preferred by boat owners because it eliminates valuation disputes after a loss.

**Actual cash value (ACV)**: The insurer pays the vessel's depreciated market value at the time of the loss. ACV policies are cheaper but can leave the owner significantly underinsured if the market has declined since the policy was written.

## Perils covered

**Named perils**: The policy lists specific covered events — fire, lightning, sinking, collision, grounding, theft, vandalism, and named storms. If the cause of loss is not on the list, it is not covered. Named perils policies are less expensive but leave gaps.

**All-risk (also called 'all perils')**: The policy covers all causes of loss except those specifically excluded. Typical exclusions include wear and tear, gradual deterioration, osmosis, manufacturer's defects, marine life fouling, ice damage (unless specifically endorsed), and war. All-risk is the standard for well-found cruising yachts and is required by most lenders.

## Protection and Indemnity (P&I)

P&I insurance covers the owner's liability to third parties: damage to other vessels, injury to crew or passengers, pollution, wreck removal, and salvage. P&I is distinct from hull insurance — you can total your own boat (hull claim) and also damage a marina dock (P&I claim) in the same incident. Most yacht policies bundle hull and P&I, but the limits may differ.

Typical P&I limits for cruising yachts range from $300,000 to $5,000,000. The choice depends on cruising area, vessel size, and whether the vessel carries passengers. Charterers should carry higher limits because of their exposure to passenger injury claims.

## Navigational limits

Every marine insurance policy specifies a cruising area — the geographic waters where the vessel is covered. A typical US East Coast policy might cover from Maine to Florida, including the Bahamas, with seasonal restrictions (no coverage south of a certain latitude during hurricane season). Extending the cruising area to include transatlantic passages, the Caribbean hurricane belt, or high-latitude waters increases the premium substantially and may require additional surveys, safety equipment, and crew qualifications.

Sailing outside the navigational limits without endorsement voids the policy entirely. This is one of the most common — and most costly — mistakes cruisers make.

## The survey requirement

Most insurers require a condition survey before issuing a policy on a vessel over 10-15 years old. The survey, conducted by an accredited marine surveyor (SAMS or NAMS in the US), assesses the vessel's structural integrity, systems, rigging, and safety equipment. The surveyor may require specific repairs or upgrades as a condition of coverage.

## Hurricane season

Policies covering the Caribbean and Gulf of Mexico typically include a named-storm deductible — a higher deductible (often 2-5% of the insured value) that applies specifically to hurricane-related damage. Some policies also include a geographic restriction requiring the vessel to be north of a certain latitude (typically 12-40N) or in a designated hurricane hole during the official hurricane season (June 1 through November 30).

## Practical advice

- Always insure on an agreed-value basis — the small premium increase is worth the certainty.
- Carry at least $1,000,000 in P&I — marina damage and injury claims add up fast.
- Read the navigational limits carefully and request endorsements before you leave.
- Complete any survey recommendations before departure — an open survey recommendation can void coverage.
- Notify your insurer of any change in cruising plans — silence voids policies.")
            .Build();
    }

    public IEnumerable<GlossaryTerm> GetGlossaryTerms(Dictionary<string, int> pillarIds)
    {
        GlossaryTerm T(
            string slug, string term, string def,
            string? pron = null,
            GlossaryRarity rarity = GlossaryRarity.Common,
            string? pillar = null,
            string[]? aliases = null)
        {
            var b = GlossaryTermBuilder.New(pillarIds)
                .Slug(slug)
                .Term(term)
                .ShortDef(def)
                .Rarity(rarity);
            if (pron != null) b.Pronunciation(pron);
            if (pillar != null) b.Pillar(pillar);
            if (aliases != null) b.Aliases(aliases);
            return b.Build();
        }

        //  LICENSING & CERTIFICATION TERMS

        yield return T("oupv", "OUPV", "Operator of Uninspected Passenger Vessels — the USCG license allowing carriage of up to six passengers for hire.",
            pron: "oh-you-pee-vee", pillar: "regulations", aliases: new[] { "six-pack", "six-pack license" });

        yield return T("master-license", "Master", "A USCG Merchant Mariner Credential authorizing the holder to command a vessel of specified tonnage carrying passengers for hire.",
            pillar: "regulations");

        yield return T("gross-tonnage", "Gross tonnage", "A measure of a vessel's total internal volume, used to determine licensing and regulatory requirements.",
            pillar: "regulations", aliases: new[] { "GT", "GRT" });

        yield return T("net-tonnage", "Net tonnage", "A measure of a vessel's cargo-carrying capacity, derived from gross tonnage by deducting non-revenue spaces.",
            rarity: GlossaryRarity.Uncommon, pillar: "regulations");

        yield return T("sea-time", "Sea time", "Documented days of service aboard a vessel, required for licensing and certification progression.",
            pillar: "regulations", aliases: new[] { "sea service", "time aboard" });

        yield return T("mmc", "MMC", "Merchant Mariner Credential — the USCG-issued document that serves as both license and identification for professional mariners.",
            pillar: "regulations", aliases: new[] { "merchant mariner credential" });

        yield return T("twic", "TWIC", "Transportation Worker Identification Credential — a biometric card required by the TSA for access to secure maritime facilities and for USCG licensing.",
            pillar: "regulations", aliases: new[] { "transportation worker identification credential" });

        yield return T("icc-cert", "ICC", "International Certificate of Competence — a UNECE document confirming recreational boating competence, widely required in European waters.",
            pillar: "regulations", aliases: new[] { "international certificate of competence" });

        yield return T("stcw-cert", "STCW", "Standards of Training, Certification and Watchkeeping — the IMO convention setting global minimum qualifications for professional seafarers.",
            pillar: "regulations", aliases: new[] { "standards of training certification and watchkeeping" });

        yield return T("bst", "BST", "Basic Safety Training — the foundational STCW module covering survival, firefighting, first aid, and safety awareness.",
            pillar: "regulations", aliases: new[] { "basic safety training" });

        yield return T("rya-cert", "RYA", "Royal Yachting Association — the UK governing body for sailing, powerboating, and windsurfing, responsible for the Yachtmaster certification scheme.",
            pillar: "regulations", aliases: new[] { "royal yachting association" });

        yield return T("asa-cert", "ASA", "American Sailing Association — the largest recreational sailing certification organization in the United States.",
            pillar: "regulations", aliases: new[] { "american sailing association" });

        yield return T("yachtmaster", "Yachtmaster", "An RYA-examined certificate of competence for yacht skippers, available at Coastal, Offshore, and Ocean levels.",
            pillar: "regulations");

        yield return T("day-skipper", "Day Skipper", "An RYA practical certificate for skippers operating in familiar waters by day; the minimum qualification for most bareboat charter companies.",
            pillar: "regulations");

        yield return T("eng1-medical", "ENG1", "The approved medical fitness certificate required by the UK MCA for all commercially endorsed seafarers.",
            rarity: GlossaryRarity.Uncommon, pillar: "regulations");

        yield return T("commercial-endorsement", "Commercial endorsement", "An addition to an RYA Yachtmaster certificate authorizing the holder to work as a professional skipper or instructor.",
            pillar: "regulations");

        //  FLAG STATE & INSURANCE TERMS

        yield return T("flag-state", "Flag state", "The country in which a vessel is registered and whose maritime laws and regulations govern it.",
            pillar: "regulations");

        yield return T("certificate-of-documentation", "Certificate of Documentation", "The official USCG document proving a vessel's nationality, ownership, and authorized use.",
            rarity: GlossaryRarity.Uncommon, pillar: "regulations", aliases: new[] { "COD", "vessel documentation" });

        yield return T("flag-of-convenience", "Flag of convenience", "Registration of a vessel in a country other than the owner's nationality, typically for tax or regulatory advantages.",
            pillar: "regulations", aliases: new[] { "FOC" });

        yield return T("port-state-control", "Port state control", "Inspection of foreign vessels by the authorities of the port they visit, to verify compliance with international safety conventions.",
            rarity: GlossaryRarity.Uncommon, pillar: "regulations", aliases: new[] { "PSC" });

        yield return T("p-and-i", "P&I", "Protection and Indemnity — marine liability insurance covering damage to third parties, injury, pollution, and salvage.",
            pillar: "regulations", aliases: new[] { "protection and indemnity", "P&I insurance" });

        yield return T("p-and-i-club", "P&I club", "A mutual insurance association of ship owners who pool their liability risks; the traditional model for commercial marine liability coverage.",
            rarity: GlossaryRarity.Uncommon, pillar: "regulations");

        yield return T("agreed-value", "Agreed value", "An insurance valuation method where the insurer and owner agree on the vessel's value at policy inception, paid in full on total loss.",
            pillar: "regulations");

        yield return T("actual-cash-value", "Actual cash value", "An insurance valuation method paying the depreciated market value of the vessel at the time of loss.",
            pillar: "regulations", aliases: new[] { "ACV" });

        yield return T("named-perils", "Named perils", "An insurance policy type that lists specific covered events; losses from unlisted causes are not covered.",
            rarity: GlossaryRarity.Uncommon, pillar: "regulations");

        yield return T("all-risk-policy", "All-risk", "An insurance policy type covering all causes of loss except those specifically excluded.",
            pillar: "regulations", aliases: new[] { "all perils" });

        yield return T("navigational-limits", "Navigational limits", "The geographic cruising area specified in a marine insurance policy; sailing outside these limits voids coverage.",
            pillar: "regulations", aliases: new[] { "cruising limits", "cruising area" });

        yield return T("marine-surveyor", "Marine surveyor", "A qualified professional who inspects vessels for condition, value, and compliance with safety standards.",
            pillar: "regulations", aliases: new[] { "surveyor" });

        yield return T("sams", "SAMS", "Society of Accredited Marine Surveyors — a US professional organization for marine surveyors.",
            rarity: GlossaryRarity.Uncommon, pillar: "regulations", aliases: new[] { "society of accredited marine surveyors" });

        yield return T("salvage", "Salvage", "The rescue of a vessel or its cargo from peril at sea; under maritime law, the salvor is entitled to a reward proportional to the value saved.",
            pillar: "regulations");
    }

    public IEnumerable<QuizSeedStub> GetQuizzes()
    {
        // No quizzes in this pack — the entries are reference material
        // about regulations and certifications, not testable sailing
        // skills. Quizzes may be added in a future pack.
        yield break;
    }
}
