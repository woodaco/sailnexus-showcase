using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Atlas;

namespace SailNexus.Data.Mappings.Atlas;

public class TopicMap : IEntityTypeConfiguration<Topic>
{
    private static readonly DateTime SeedDate = new(2026, 4, 5, 0, 0, 0, DateTimeKind.Utc);

    public void Configure(EntityTypeBuilder<Topic> builder)
    {
        builder.ToTable("Atlas_Topics");

        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedOnAdd();

        builder.Property(t => t.Slug).IsRequired().HasMaxLength(64);
        builder.Property(t => t.Name).IsRequired().HasMaxLength(128);
        builder.Property(t => t.Tagline).HasMaxLength(256);
        builder.Property(t => t.Description).HasMaxLength(2000);
        builder.Property(t => t.IconName).HasMaxLength(64);
        builder.Property(t => t.CreatedDate).HasDefaultValueSql("GETUTCDATE()");

        builder.HasOne(t => t.Pillar)
            .WithMany(p => p.Topics)
            .HasForeignKey(t => t.PillarId)
            .OnDelete(DeleteBehavior.Cascade);

        // Slug is unique within a pillar (so the same slug "knots" could
        // theoretically exist under different pillars, though we won't).
        builder.HasIndex(t => new { t.PillarId, t.Slug })
            .IsUnique()
            .HasDatabaseName("IX_Atlas_Topics_PillarId_Slug");

        builder.HasIndex(t => t.PillarId)
            .HasDatabaseName("IX_Atlas_Topics_PillarId");

        // Seed ~30 topics across the 15 pillars. The list is deliberately
        // conservative — Phase 1 content authoring will expand it as needed.
        builder.HasData(
            // Fundamentals (pillar 1)
            T(1, 1, "points-of-sail", "Points of Sail", "Close-hauled, reach, run, and the no-go zone"),
            T(2, 1, "wind-and-physics", "Wind & Physics", "True vs apparent wind, lift, drag, and hull speed"),
            T(3, 1, "nomenclature", "Nomenclature", "The working vocabulary of a sailing vessel"),

            // Boat Anatomy (pillar 2)
            T(4, 2, "hull-types", "Hull Types", "Monohull, catamaran, trimaran, proa"),
            T(5, 2, "keel-and-rudder", "Keel & Rudder", "Full, fin, bulb, lifting, and balanced rudders"),
            T(6, 2, "rigs-and-sails", "Rigs & Sails", "Sloops, cutters, ketches, and the sails they fly"),

            // Seamanship (pillar 3)
            T(7, 3, "knots", "Knots", "The twenty knots every sailor must know"),
            T(8, 3, "anchoring", "Anchoring", "Setting, scope, and the sleep-at-anchor contract"),
            T(9, 3, "docking", "Docking & Line Handling", "Spring lines, prop walk, and the docking dance"),
            T(10, 3, "sail-trim", "Sail Trim", "Reading telltales and tuning for drive"),

            // Navigation (pillar 4)
            T(11, 4, "charts-and-piloting", "Charts & Piloting", "Coastal piloting, dead reckoning, and fixes"),
            T(12, 4, "buoyage", "Buoyage & Lights", "IALA-A, IALA-B, lateral, cardinal, and safe water marks"),
            T(13, 4, "celestial", "Celestial Navigation", "The sextant, sight reduction, and the noon sight"),
            T(14, 4, "electronics", "Electronics", "GPS, AIS, radar, chartplotters, and ECDIS"),

            // Weather (pillar 5)
            T(15, 5, "synoptic", "Synoptic Weather", "Fronts, isobars, and the big picture"),
            T(16, 5, "tropical-systems", "Tropical Systems", "Hurricanes, cyclones, and how to avoid them"),
            T(17, 5, "routing", "Weather Routing", "GRIB files, polar diagrams, and weather windows"),

            // COLREGS (pillar 6)
            T(18, 6, "give-way-and-stand-on", "Give-Way & Stand-On", "Who yields to whom and why"),
            T(19, 6, "lights-and-shapes", "Lights & Shapes", "What the lights mean at night"),

            // Safety (pillar 7)
            T(20, 7, "man-overboard", "Man Overboard", "Recovery under sail and power"),
            T(21, 7, "emergency-gear", "Emergency Gear", "EPIRBs, PLBs, flares, and liferafts"),

            // Passage-Making (pillar 8)
            T(22, 8, "heavy-weather", "Heavy Weather Tactics", "Heaving-to, running off, and storm tactics"),
            T(23, 8, "provisioning", "Provisioning & Watches", "Feeding and resting the crew across oceans"),

            // Racing (pillar 9)
            T(24, 9, "rules-of-sailing", "Racing Rules", "Right of way, protests, and mark roundings"),
            T(25, 9, "great-races", "The Great Races", "America's Cup, Vendée Globe, Fastnet, Sydney-Hobart"),

            // Boat Systems (pillar 10)
            T(26, 10, "engines-and-electrical", "Engines & Electrical", "Diesel care, batteries, and charging"),
            T(27, 10, "rigging-care", "Rigging Care", "Standing and running rigging inspection and replacement"),

            // History (pillar 11)
            T(28, 11, "age-of-sail", "Age of Sail", "Caravels, galleons, East Indiamen, and clipper ships"),
            T(29, 11, "modern-voyagers", "Modern Voyagers", "Slocum, Moitessier, Knox-Johnston, MacArthur"),

            // Iconic Boats (pillar 12)
            T(30, 12, "dinghies-and-keelboats", "Dinghies & Keelboats", "The classes that shaped modern sailing"),

            // Geography (pillar 13)
            T(31, 13, "cruising-grounds", "Cruising Grounds", "The world's great sailing regions"),
            T(32, 13, "famous-passages", "Famous Passages", "Ocean crossings and legendary routes"),

            // Culture (pillar 14)
            T(33, 14, "sailing-literature", "Sailing Literature", "The canon of sailing books and writing"),
            T(34, 14, "modern-media", "Modern Media", "Podcasts, YouTube, and the digital cruising generation"),

            // Regulations (pillar 15)
            T(35, 15, "licensing-and-certifications", "Licensing & Certifications", "USCG, RYA, ASA, ICC, and STCW"),
            T(36, 15, "flag-state-and-insurance", "Flag State & Insurance", "Registration, documentation, and marine insurance")
        );
    }

    private static Topic T(int id, int pillarId, string slug, string name, string tagline)
    {
        // Compute sort order from id so seed order = display order within a pillar.
        return new Topic
        {
            Id = id,
            PillarId = pillarId,
            Slug = slug,
            Name = name,
            Tagline = tagline,
            Description = tagline,
            IconName = "Waypoints",
            SortOrder = id,
            CreatedDate = SeedDate,
        };
    }
}
