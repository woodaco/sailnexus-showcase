using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Atlas;

namespace SailNexus.Data.Mappings.Atlas;

public class PillarMap : IEntityTypeConfiguration<Pillar>
{
    // Seed timestamp is a constant so migrations don't churn on every
    // re-scaffold. Picked to match the plan creation date.
    private static readonly DateTime SeedDate = new(2026, 4, 5, 0, 0, 0, DateTimeKind.Utc);

    public void Configure(EntityTypeBuilder<Pillar> builder)
    {
        builder.ToTable("Atlas_Pillars");

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedOnAdd();

        builder.Property(p => p.Slug).IsRequired().HasMaxLength(64);
        builder.Property(p => p.Name).IsRequired().HasMaxLength(128);
        builder.Property(p => p.Tagline).HasMaxLength(256);
        builder.Property(p => p.Description).HasMaxLength(2000);
        builder.Property(p => p.IconName).HasMaxLength(64);
        builder.Property(p => p.GradientFrom).HasMaxLength(64);
        builder.Property(p => p.GradientTo).HasMaxLength(64);
        builder.Property(p => p.ConstellationIauCode).HasMaxLength(8);
        builder.Property(p => p.ConstellationDisplayName).HasMaxLength(64);
        builder.Property(p => p.CreatedDate).HasDefaultValueSql("GETUTCDATE()");

        builder.HasIndex(p => p.Slug)
            .IsUnique()
            .HasDatabaseName("IX_Atlas_Pillars_Slug");

        builder.HasIndex(p => p.SortOrder)
            .HasDatabaseName("IX_Atlas_Pillars_SortOrder");

        // Seed the fixed 15-pillar taxonomy. Icons are Lucide names that
        // exist in the current @lucide/svelte dependency. Gradients use
        // the maritime palette already in tailwind.config.js.
        builder.HasData(
            new Pillar
            {
                Id = 1,
                Slug = "fundamentals",
                Name = "Fundamentals",
                Tagline = "The physics, language, and core feel of sailing",
                Description = "Everything a first-timer needs before stepping aboard: points of sail, true vs apparent wind, hull speed and righting moment, the vocabulary of lines and sails, and the intuition that turns wind into forward motion.",
                IconName = "Compass",
                GradientFrom = "from-ocean-500",
                GradientTo = "to-aqua-400",
                SortOrder = 1,
                ConstellationIauCode = "UMi",
                ConstellationDisplayName = "Ursa Minor",
                CreatedDate = SeedDate,
            },
            new Pillar
            {
                Id = 2,
                Slug = "boat-anatomy",
                Name = "Boat Anatomy & Types",
                Tagline = "Hulls, keels, rigs, sails — what every boat is made of",
                Description = "Monohulls, catamarans, trimarans, full keels and fin keels, sloops and cutters and ketches, mainsails and genoas and Code 0s. Learn to read a boat the way a designer does.",
                IconName = "Sailboat",
                GradientFrom = "from-ocean-600",
                GradientTo = "to-ocean-400",
                SortOrder = 2,
                ConstellationIauCode = "Vel",
                ConstellationDisplayName = "Vela",
                CreatedDate = SeedDate,
            },
            new Pillar
            {
                Id = 3,
                Slug = "seamanship",
                Name = "Seamanship",
                Tagline = "Knots, lines, anchoring, docking, sail trim — the hands-on craft",
                Description = "The working knowledge of running a boat: twenty essential knots, how to cleat a line, how to set and retrieve an anchor, how to dock in wind, how to reef before it gets bad, how to trim for speed.",
                IconName = "Anchor",
                GradientFrom = "from-coral-500",
                GradientTo = "to-sunset-400",
                SortOrder = 3,
                ConstellationIauCode = "Ori",
                ConstellationDisplayName = "Orion",
                CreatedDate = SeedDate,
            },
            new Pillar
            {
                Id = 4,
                Slug = "navigation",
                Name = "Navigation",
                Tagline = "Charts, compass, celestial, GPS — finding your way at sea",
                Description = "Dead reckoning and coastal piloting, chart reading and IALA buoyage, magnetic variation and deviation, AIS and radar, and the old arts of the sextant and sight reduction.",
                IconName = "Navigation",
                GradientFrom = "from-aqua-500",
                GradientTo = "to-ocean-300",
                SortOrder = 4,
                ConstellationIauCode = "UMa",
                ConstellationDisplayName = "Ursa Major",
                CreatedDate = SeedDate,
            },
            new Pillar
            {
                Id = 5,
                Slug = "weather",
                Name = "Weather & Meteorology",
                Tagline = "Reading the sky, GRIB files, tropical systems, routing",
                Description = "Synoptic charts and fronts, trade winds and sea breezes, squalls and tropical systems, Beaufort scale and weather windows. The skills that keep you in the good weather and out of the bad.",
                IconName = "Wind",
                GradientFrom = "from-aqua-400",
                GradientTo = "to-aqua-200",
                SortOrder = 5,
                ConstellationIauCode = "Aqr",
                ConstellationDisplayName = "Aquarius",
                CreatedDate = SeedDate,
            },
            new Pillar
            {
                Id = 6,
                Slug = "colregs",
                Name = "Rules of the Road",
                Tagline = "COLREGS — stand-on, give-way, lights, shapes, sound signals",
                Description = "The 38 International Regulations for Preventing Collisions at Sea: who gives way, who stands on, what the lights mean at night, what the shapes mean by day, and how to read a crossing situation instantly.",
                IconName = "TrafficCone",
                GradientFrom = "from-coral-600",
                GradientTo = "to-coral-400",
                SortOrder = 6,
                ConstellationIauCode = "Lib",
                ConstellationDisplayName = "Libra",
                CreatedDate = SeedDate,
            },
            new Pillar
            {
                Id = 7,
                Slug = "safety",
                Name = "Safety & Emergency",
                Tagline = "PFDs, tethers, EPIRBs, MOB, liferafts — staying alive at sea",
                Description = "Life jackets and harnesses, jacklines and tethers, EPIRBs and PLBs, liferafts and flares, man-overboard recovery, fire at sea, dismasting, medical emergencies, and cold-water survival.",
                IconName = "LifeBuoy",
                GradientFrom = "from-coral-500",
                GradientTo = "to-coral-300",
                SortOrder = 7,
                ConstellationIauCode = "Cru",
                ConstellationDisplayName = "Crux",
                CreatedDate = SeedDate,
            },
            new Pillar
            {
                Id = 8,
                Slug = "passage-making",
                Name = "Passage-Making",
                Tagline = "Bluewater cruising, watch schedules, heavy weather, storm tactics",
                Description = "Planning and executing an ocean crossing: provisioning, watches, departure weather, heavy weather tactics, heaving-to, drogues and sea anchors, and the judgment that comes with thousands of miles under the keel.",
                IconName = "Waves",
                GradientFrom = "from-ocean-700",
                GradientTo = "to-ocean-400",
                SortOrder = 8,
                ConstellationIauCode = "Cyg",
                ConstellationDisplayName = "Cygnus",
                CreatedDate = SeedDate,
            },
            new Pillar
            {
                Id = 9,
                Slug = "racing",
                Name = "Racing",
                Tagline = "Starts, tactics, rules, handicapping, major events",
                Description = "From club dinghy races to the Vendée Globe: start sequences, mark roundings, the Racing Rules of Sailing, PHRF and IRC and ORC handicapping, and the greatest ocean races in the world.",
                IconName = "Trophy",
                GradientFrom = "from-sunset-500",
                GradientTo = "to-coral-400",
                SortOrder = 9,
                ConstellationIauCode = "Leo",
                ConstellationDisplayName = "Leo",
                CreatedDate = SeedDate,
            },
            new Pillar
            {
                Id = 10,
                Slug = "boat-systems",
                Name = "Boat Systems & Maintenance",
                Tagline = "Rigging, engines, electrical, plumbing, autopilot, keeping it all running",
                Description = "Standing and running rigging, diesel engine care, 12V and 24V electrical systems, watermakers and refrigeration, autopilots and windvanes, anti-fouling and osmosis. The work that never stops.",
                IconName = "Wrench",
                GradientFrom = "from-ocean-500",
                GradientTo = "to-ocean-300",
                SortOrder = 10,
                ConstellationIauCode = "Cas",
                ConstellationDisplayName = "Cassiopeia",
                CreatedDate = SeedDate,
            },
            new Pillar
            {
                Id = 11,
                Slug = "history",
                Name = "History of Sail",
                Tagline = "2,000 years: Phoenicians, Polynesians, Vikings, clippers, foils",
                Description = "Phoenician traders and Greek triremes, Polynesian wayfinding, Viking longships, Arab dhows, Chinese junks, caravels and galleons, clipper ships, Slocum and Moitessier, the foiling era. The longest continuous human story on water.",
                IconName = "Scroll",
                GradientFrom = "from-sunset-600",
                GradientTo = "to-coral-400",
                SortOrder = 11,
                ConstellationIauCode = "Sco",
                ConstellationDisplayName = "Scorpius",
                CreatedDate = SeedDate,
            },
            new Pillar
            {
                Id = 12,
                Slug = "iconic-boats",
                Name = "Iconic Boats & Classes",
                Tagline = "From the Optimist to the AC75 — the boats that define the sport",
                Description = "Lasers and Optimists and 420s, J/24 and Dragon and Star, Mini 6.50 and Class 40 and IMOCA 60, Maxi and TP52, and the America's Cup classes from J-class through the AC75 foilers.",
                IconName = "Ship",
                GradientFrom = "from-ocean-600",
                GradientTo = "to-aqua-400",
                SortOrder = 12,
                ConstellationIauCode = "Pup",
                ConstellationDisplayName = "Puppis",
                CreatedDate = SeedDate,
            },
            new Pillar
            {
                Id = 13,
                Slug = "geography",
                Name = "Geography of Sailing",
                Tagline = "Cruising grounds, passages, trade wind routes, famous capes",
                Description = "The Caribbean, Med, and Pacific Northwest; the Baltic, Aegean, and South Pacific; the Atlantic Circle, the Coconut Milk Run, and the Southern Ocean; Cape Horn, Cape of Good Hope, and the Drake Passage.",
                IconName = "Globe2",
                GradientFrom = "from-aqua-600",
                GradientTo = "to-aqua-300",
                SortOrder = 13,
                ConstellationIauCode = "Cen",
                ConstellationDisplayName = "Centaurus",
                CreatedDate = SeedDate,
            },
            new Pillar
            {
                Id = 14,
                Slug = "culture",
                Name = "Culture & Literature",
                Tagline = "Bowditch, Slocum, Moitessier, Pardey — the canon of sailing writing",
                Description = "American Practical Navigator, Sailing Alone Around the World, The Long Way, Heavy Weather Sailing, The Annapolis Book of Seamanship, Calder's mechanical manual, and the YouTube era that made the cruising dream viral.",
                IconName = "BookOpen",
                GradientFrom = "from-coral-500",
                GradientTo = "to-sunset-300",
                SortOrder = 14,
                ConstellationIauCode = "Lyr",
                ConstellationDisplayName = "Lyra",
                CreatedDate = SeedDate,
            },
            new Pillar
            {
                Id = 15,
                Slug = "regulations",
                Name = "Regulations & Certifications",
                Tagline = "USCG, RYA, ASA, ICC, STCW — the papers that matter",
                Description = "USCG licensing from OUPV to 100-ton Master, RYA from Competent Crew to Yachtmaster Ocean, ASA 101 through 118, International Certificate of Competence, STCW, flag state registration, and insurance categories.",
                IconName = "FileBadge",
                GradientFrom = "from-ocean-700",
                GradientTo = "to-ocean-500",
                SortOrder = 15,
                ConstellationIauCode = "Gem",
                ConstellationDisplayName = "Gemini",
                CreatedDate = SeedDate,
            }
        );
    }
}
