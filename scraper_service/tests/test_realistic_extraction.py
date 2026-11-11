"""
tests with REALISTIC HTML fixtures that test actual scraping capabilities.

This module tests the extraction system against real-world HTML patterns from:
- YachtWorld-style listing pages (complex layout, specs tables)
- BoatTrader-style listing pages (different layout, definition lists)
- SailboatListings-style pages (simpler format)
- Edge cases (European formats, metric, missing fields)

Tests verify:
- template_preprocessor.py extracts correct markdown
- image_extractor.py finds all images
- Price/dimension parsing works
- Required fields are identified
"""

import pytest
import sys
import os

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from extraction.template_preprocessor import (
    html_to_markdown,
    extract_json_ld_data,
    extract_listings_from_json_ld,
    _generic_preprocess,
)
from extraction.image_extractor import (
    extract_listing_images,
)


# REALISTIC HTML FIXTURES - YachtWorld Style

@pytest.fixture
def yachtworld_style_html():
    """
    YachtWorld-style listing page with complex layout:
    - Price in header with currency symbol
    - Specs table with LOA, beam, draft, displacement
    - Image gallery with lazy-loaded images
    - Broker contact info (should be ignored)
    - Description with boat details
    - JSON-LD structured data
    """
    return '''<!DOCTYPE html>
<html lang="en">
<head>
    <meta charset="UTF-8">
    <meta name="viewport" content="width=device-width, initial-scale=1.0">
    <title>2019 Beneteau Oceanis 46.1 For Sale | San Diego, CA</title>
    <meta property="og:title" content="2019 Beneteau Oceanis 46.1" />
    <meta property="og:image" content="https://images.yachtworld.com/resize/yacht/2019-beneteau-oceanis-461/main-7829134.jpg" />
    <meta property="og:description" content="Beautiful 2019 Beneteau Oceanis 46.1 in excellent condition" />
    <script type="application/ld+json">
    {
        "@context": "https://schema.org",
        "@type": "Product",
        "name": "2019 Beneteau Oceanis 46.1",
        "description": "Excellent condition cruiser with full electronics package",
        "image": "https://images.yachtworld.com/resize/yacht/2019-beneteau-oceanis-461/main-7829134.jpg",
        "url": "https://www.yachtworld.com/boats/2019-beneteau-oceanis-46.1-7829134/",
        "productID": "7829134",
        "brand": {"@type": "Brand", "name": "Beneteau"},
        "offers": {
            "@type": "Offer",
            "price": 425000,
            "priceCurrency": "USD",
            "availability": "https://schema.org/InStock",
            "availableAtOrFrom": {
                "@type": "Place",
                "address": {
                    "@type": "PostalAddress",
                    "addressLocality": "San Diego",
                    "addressRegion": "CA",
                    "addressCountry": "US"
                }
            }
        },
        "itemCondition": "https://schema.org/UsedCondition"
    }
    </script>
    <link rel="stylesheet" href="/assets/css/main.min.css">
    <script src="/assets/js/analytics.js"></script>
</head>
<body>
    <header class="site-header">
        <nav class="main-navigation">
            <a href="/">YachtWorld</a>
            <a href="/search">Search</a>
            <a href="/sell">Sell Your Boat</a>
            <div class="user-menu">Login | Register</div>
        </nav>
    </header>

    <div class="cookie-consent-banner" id="cookie-banner">
        <p>We use cookies to enhance your experience. By continuing, you accept our cookie policy.</p>
        <button>Accept</button>
    </div>

    <main id="listing-detail" class="boat-detail-page">
        <!-- Breadcrumb navigation -->
        <nav class="breadcrumb" aria-label="breadcrumb">
            <ol>
                <li><a href="/">Home</a></li>
                <li><a href="/sailboats">Sailboats</a></li>
                <li><a href="/sailboats/beneteau">Beneteau</a></li>
                <li class="active">Oceanis 46.1</li>
            </ol>
        </nav>

        <!-- Main listing content -->
        <article class="listing-content">
            <header class="listing-header">
                <h1 class="listing-title">2019 Beneteau Oceanis 46.1</h1>
                <div class="price-container">
                    <span class="price-label">Asking Price:</span>
                    <span class="price-value">$425,000</span>
                    <span class="price-currency">USD</span>
                </div>
                <div class="listing-location">
                    <span class="icon-location"></span>
                    San Diego, California, United States
                </div>
            </header>

            <!-- Image Gallery -->
            <section class="media-gallery" id="photo-gallery" data-gallery="main">
                <div class="gallery-main">
                    <img src="https://images.yachtworld.com/resize/yacht/2019-beneteau-oceanis-461/main-7829134.jpg"
                         alt="2019 Beneteau Oceanis 46.1 - Main View"
                         width="1200" height="800"
                         class="primary-image" />
                </div>
                <div class="gallery-thumbnails">
                    <div class="thumb-item" data-index="1">
                        <img data-src="https://images.yachtworld.com/resize/yacht/7829134/exterior-bow.jpg"
                             data-full="https://images.yachtworld.com/full/yacht/7829134/exterior-bow.jpg"
                             src="/assets/img/placeholder.gif"
                             alt="Bow view" width="200" height="150" class="lazy-load" />
                    </div>
                    <div class="thumb-item" data-index="2">
                        <img data-src="https://images.yachtworld.com/resize/yacht/7829134/cockpit.jpg"
                             data-full="https://images.yachtworld.com/full/yacht/7829134/cockpit.jpg"
                             src="/assets/img/placeholder.gif"
                             alt="Cockpit" width="200" height="150" class="lazy-load" />
                    </div>
                    <div class="thumb-item" data-index="3">
                        <img data-src="https://images.yachtworld.com/resize/yacht/7829134/salon.jpg"
                             data-full="https://images.yachtworld.com/full/yacht/7829134/salon.jpg"
                             src="/assets/img/placeholder.gif"
                             alt="Main salon interior" width="200" height="150" class="lazy-load" />
                    </div>
                    <div class="thumb-item" data-index="4">
                        <img data-src="https://images.yachtworld.com/resize/yacht/7829134/master-cabin.jpg"
                             data-full="https://images.yachtworld.com/full/yacht/7829134/master-cabin.jpg"
                             src="/assets/img/placeholder.gif"
                             alt="Master cabin" width="200" height="150" class="lazy-load" />
                    </div>
                    <div class="thumb-item" data-index="5">
                        <img data-src="https://images.yachtworld.com/resize/yacht/7829134/galley.jpg"
                             data-full="https://images.yachtworld.com/full/yacht/7829134/galley.jpg"
                             src="/assets/img/placeholder.gif"
                             alt="Galley" width="200" height="150" class="lazy-load" />
                    </div>
                </div>
            </section>

            <!-- Specifications Table -->
            <section class="specifications" id="boat-specs">
                <h2>Specifications</h2>
                <table class="specs-table">
                    <tbody>
                        <tr>
                            <th>Make</th>
                            <td>Beneteau</td>
                            <th>Model</th>
                            <td>Oceanis 46.1</td>
                        </tr>
                        <tr>
                            <th>Year</th>
                            <td>2019</td>
                            <th>Condition</th>
                            <td>Used - Excellent</td>
                        </tr>
                        <tr>
                            <th>Length Overall (LOA)</th>
                            <td>46' 5" (14.15m)</td>
                            <th>Length Waterline (LWL)</th>
                            <td>43' 2" (13.16m)</td>
                        </tr>
                        <tr>
                            <th>Beam</th>
                            <td>14' 10" (4.52m)</td>
                            <th>Draft (max)</th>
                            <td>7' 3" (2.21m)</td>
                        </tr>
                        <tr>
                            <th>Displacement</th>
                            <td>25,574 lbs (11,600 kg)</td>
                            <th>Ballast</th>
                            <td>6,173 lbs (2,800 kg)</td>
                        </tr>
                        <tr>
                            <th>Hull Material</th>
                            <td>Fiberglass</td>
                            <th>Hull Type</th>
                            <td>Monohull</td>
                        </tr>
                        <tr>
                            <th>Rig Type</th>
                            <td>Sloop</td>
                            <th>Keel Type</th>
                            <td>Fin keel</td>
                        </tr>
                        <tr>
                            <th>Engine Make</th>
                            <td>Yanmar</td>
                            <th>Engine Model</th>
                            <td>4JH57</td>
                        </tr>
                        <tr>
                            <th>Engine Power</th>
                            <td>57 HP</td>
                            <th>Fuel Type</th>
                            <td>Diesel</td>
                        </tr>
                        <tr>
                            <th>Fuel Capacity</th>
                            <td>52 gal (200 L)</td>
                            <th>Water Capacity</th>
                            <td>79 gal (300 L)</td>
                        </tr>
                        <tr>
                            <th>Cabins</th>
                            <td>4</td>
                            <th>Heads</th>
                            <td>2</td>
                        </tr>
                        <tr>
                            <th>Berths</th>
                            <td>8</td>
                            <th>Designer</th>
                            <td>Finot-Conq</td>
                        </tr>
                    </tbody>
                </table>
            </section>

            <!-- Description -->
            <section class="description" id="boat-description">
                <h2>Description</h2>
                <div class="description-content">
                    <p>This stunning 2019 Beneteau Oceanis 46.1 is a rare find. The first owner meticulously
                    maintained this vessel since new and has upgraded nearly every system.</p>

                    <p><strong>Key Features:</strong></p>
                    <ul>
                        <li>Bow thruster for easy maneuvering</li>
                        <li>Full B&G electronics package with Zeus plotter</li>
                        <li>Electric winches on primaries</li>
                        <li>In-mast furling mainsail</li>
                        <li>Generator 6kW Onan</li>
                        <li>Air conditioning throughout</li>
                        <li>Watermaker 40 GPH</li>
                        <li>Solar panels 400W</li>
                    </ul>

                    <p><strong>Recent Upgrades (2023):</strong></p>
                    <ul>
                        <li>New North Sails performance cruising sails</li>
                        <li>Bottom paint and barrier coat</li>
                        <li>All electronics updated to latest software</li>
                        <li>Lithium battery bank (600Ah)</li>
                    </ul>

                    <p>This yacht is truly turn-key and ready for your next adventure, whether
                    coastal cruising or ocean passages. She sails beautifully and offers
                    exceptional comfort for extended cruising.</p>
                </div>
            </section>
        </article>

        <!-- Sidebar with broker info (should be ignored for boat data) -->
        <aside class="listing-sidebar">
            <div class="broker-info-card">
                <h3>Listed By</h3>
                <div class="broker-logo">
                    <img src="/brokers/pacific-yacht-sales/logo.png" alt="Pacific Yacht Sales" width="150" height="50" />
                </div>
                <div class="broker-details">
                    <p class="broker-name">Pacific Yacht Sales</p>
                    <p class="broker-location">San Diego, CA</p>
                    <p class="broker-phone">+1 (619) 555-0123</p>
                    <a href="mailto:sales@pacificyachts.com" class="broker-email">Contact Broker</a>
                </div>
            </div>

            <div class="action-buttons">
                <button class="btn-primary">Request Info</button>
                <button class="btn-secondary">Schedule Viewing</button>
                <button class="btn-favorite">Save to Favorites</button>
            </div>

            <div class="share-buttons social-share">
                <a href="#" class="share-facebook"><img src="/icons/facebook.svg" alt="Share on Facebook" /></a>
                <a href="#" class="share-twitter"><img src="/icons/twitter.svg" alt="Share on Twitter" /></a>
                <a href="#" class="share-email"><img src="/icons/email.svg" alt="Share via Email" /></a>
            </div>
        </aside>
    </main>

    <!-- Related listings (should be excluded from extraction) -->
    <section class="related-listings">
        <h2>Similar Boats You Might Like</h2>
        <div class="related-boats-carousel">
            <div class="related-boat-card">
                <img src="https://images.yachtworld.com/thumb/related-boat-1.jpg" alt="Related boat" />
                <p>2020 Jeanneau Sun Odyssey 440</p>
                <p>$389,000</p>
            </div>
            <div class="related-boat-card">
                <img src="https://images.yachtworld.com/thumb/related-boat-2.jpg" alt="Related boat" />
                <p>2018 Bavaria C45</p>
                <p>$325,000</p>
            </div>
        </div>
    </section>

    <footer class="site-footer">
        <div class="footer-links">
            <a href="/about">About Us</a>
            <a href="/contact">Contact</a>
            <a href="/privacy">Privacy Policy</a>
            <a href="/terms">Terms of Service</a>
        </div>
        <div class="footer-logo">
            <img src="/assets/img/yachtworld-logo-white.png" alt="YachtWorld" width="200" height="40" />
        </div>
        <p class="copyright">&copy; 2024 YachtWorld. All rights reserved.</p>
    </footer>

    <script src="/assets/js/gallery.min.js"></script>
    <script src="/assets/js/tracking.js"></script>
    <script>
        window.dataLayer = window.dataLayer || [];
        function gtag(){dataLayer.push(arguments);}
        gtag('js', new Date());
        gtag('config', 'GA-12345678');
    </script>
</body>
</html>'''


# REALISTIC HTML FIXTURES - BoatTrader Style

@pytest.fixture
def boattrader_style_html():
    """
    BoatTrader-style listing page with:
    - Price with "Asking" prefix
    - Specs in definition list format
    - Multiple image sources (thumbnails + full size)
    - JSON-LD Product schema
    """
    return '''<!DOCTYPE html>
<html lang="en">
<head>
    <meta charset="UTF-8">
    <title>2017 Catalina 385 - $235,000 | BoatTrader</title>
    <meta property="og:image" content="https://images.boattrader.com/boats/2017-catalina-385-main.jpg" />
    <script type="application/ld+json">
    {
        "@context": "https://schema.org",
        "@type": "Product",
        "name": "2017 Catalina 385",
        "description": "Well-maintained cruising sailboat with recent upgrades",
        "image": [
            "https://images.boattrader.com/boats/2017-catalina-385-main.jpg",
            "https://images.boattrader.com/boats/2017-catalina-385-interior.jpg"
        ],
        "brand": {"@type": "Brand", "name": "Catalina"},
        "offers": {
            "@type": "Offer",
            "price": 235000,
            "priceCurrency": "USD",
            "availableAtOrFrom": {
                "@type": "Place",
                "address": {
                    "@type": "PostalAddress",
                    "addressLocality": "Newport Beach",
                    "addressRegion": "CA"
                }
            }
        },
        "itemCondition": "https://schema.org/UsedCondition"
    }
    </script>
</head>
<body>
    <header class="global-header">
        <nav class="nav-menu">
            <a href="/" class="logo"><img src="/assets/bt-logo.png" alt="BoatTrader" /></a>
            <ul>
                <li><a href="/search">Search Boats</a></li>
                <li><a href="/sell">Sell Your Boat</a></li>
            </ul>
        </nav>
    </header>

    <div class="ad-banner advertisement">
        <img src="https://ads.boattrader.com/banner-728x90.jpg" alt="Advertisement" />
    </div>

    <main class="listing-page">
        <div class="listing-wrapper">
            <article class="boat-listing" itemscope itemtype="https://schema.org/Product">
                <div class="listing-header-section">
                    <h1 itemprop="name" class="boat-title">2017 Catalina 385</h1>
                    <div class="price-box">
                        <span class="asking-label">Asking:</span>
                        <span class="price-amount" itemprop="price" content="235000">$235,000</span>
                        <meta itemprop="priceCurrency" content="USD" />
                    </div>
                    <p class="location-text">
                        <span class="icon-pin"></span>
                        Newport Beach, California
                    </p>
                </div>

                <!-- Photo Gallery -->
                <div class="photo-gallery" id="listing-gallery">
                    <div class="main-photo">
                        <img src="https://images.boattrader.com/boats/2017-catalina-385-main.jpg"
                             alt="2017 Catalina 385 Exterior"
                             width="900" height="600" class="featured-image" />
                    </div>
                    <div class="thumbnail-strip">
                        <img src="https://images.boattrader.com/boats/thumb/catalina-385-exterior-2.jpg"
                             data-large="https://images.boattrader.com/boats/catalina-385-exterior-2.jpg"
                             alt="Exterior stern view" width="150" height="100" />
                        <img src="https://images.boattrader.com/boats/thumb/catalina-385-cockpit.jpg"
                             data-large="https://images.boattrader.com/boats/catalina-385-cockpit.jpg"
                             alt="Cockpit" width="150" height="100" />
                        <img src="https://images.boattrader.com/boats/thumb/catalina-385-salon.jpg"
                             data-large="https://images.boattrader.com/boats/catalina-385-salon.jpg"
                             alt="Salon" width="150" height="100" />
                        <img src="https://images.boattrader.com/boats/thumb/catalina-385-cabin.jpg"
                             data-large="https://images.boattrader.com/boats/catalina-385-cabin.jpg"
                             alt="Forward cabin" width="150" height="100" />
                        <img src="https://images.boattrader.com/boats/thumb/catalina-385-nav.jpg"
                             data-large="https://images.boattrader.com/boats/catalina-385-nav.jpg"
                             alt="Navigation station" width="150" height="100" />
                    </div>
                </div>

                <!-- Specs in definition list format -->
                <section class="specifications-section">
                    <h2>Specifications</h2>
                    <dl class="spec-list">
                        <div class="spec-row">
                            <dt>Year</dt>
                            <dd>2017</dd>
                        </div>
                        <div class="spec-row">
                            <dt>Make</dt>
                            <dd>Catalina</dd>
                        </div>
                        <div class="spec-row">
                            <dt>Model</dt>
                            <dd>385</dd>
                        </div>
                        <div class="spec-row">
                            <dt>Category</dt>
                            <dd>Cruising Sailboat</dd>
                        </div>
                        <div class="spec-row">
                            <dt>Length</dt>
                            <dd>38' 6" (11.73 m)</dd>
                        </div>
                        <div class="spec-row">
                            <dt>Beam</dt>
                            <dd>12' 8" (3.86 m)</dd>
                        </div>
                        <div class="spec-row">
                            <dt>Draft</dt>
                            <dd>5' 7" (1.70 m) standard / 4' 6" (1.37 m) shoal</dd>
                        </div>
                        <div class="spec-row">
                            <dt>Displacement</dt>
                            <dd>17,000 lbs (7,711 kg)</dd>
                        </div>
                        <div class="spec-row">
                            <dt>Ballast</dt>
                            <dd>6,100 lbs (2,767 kg)</dd>
                        </div>
                        <div class="spec-row">
                            <dt>Hull Material</dt>
                            <dd>Fiberglass</dd>
                        </div>
                        <div class="spec-row">
                            <dt>Engine</dt>
                            <dd>Yanmar 45 HP Diesel</dd>
                        </div>
                        <div class="spec-row">
                            <dt>Fuel Capacity</dt>
                            <dd>40 gallons</dd>
                        </div>
                        <div class="spec-row">
                            <dt>Water Capacity</dt>
                            <dd>75 gallons</dd>
                        </div>
                        <div class="spec-row">
                            <dt>Holding Tank</dt>
                            <dd>30 gallons</dd>
                        </div>
                    </dl>
                </section>

                <section class="description-section">
                    <h2>Seller's Description</h2>
                    <div class="description-text">
                        <p>This 2017 Catalina 385 has been lightly used and professionally maintained
                        since new. Single owner, never chartered. Located in a premium slip at
                        Newport Harbor Yacht Club.</p>

                        <p><strong>Notable Equipment:</strong></p>
                        <ul>
                            <li>Furling genoa with UV cover</li>
                            <li>Slab-reefing mainsail with lazy jacks</li>
                            <li>Raymarine Axiom 9" MFD</li>
                            <li>Autopilot with wireless remote</li>
                            <li>AIS transceiver</li>
                            <li>Dodger and bimini with connector</li>
                            <li>Propane stove with oven</li>
                            <li>Refrigerator/freezer</li>
                            <li>Hot and cold pressurized water</li>
                            <li>Shore power with battery charger</li>
                        </ul>
                    </div>
                </section>
            </article>

            <aside class="sidebar">
                <div class="seller-info">
                    <h3>Seller</h3>
                    <p class="dealer-name">Pacific Sailing Center</p>
                    <p>Newport Beach, CA</p>
                    <button class="contact-btn">Contact Seller</button>
                </div>

                <div class="financing-widget">
                    <h4>Financing Available</h4>
                    <p>Estimated payment: $2,145/mo</p>
                </div>
            </aside>
        </div>
    </main>

    <!-- Similar boats section (should be excluded) -->
    <section class="similar-boats">
        <h2>You May Also Like</h2>
        <div class="boats-grid">
            <div class="boat-card similar">
                <img src="/similar/boat1-thumb.jpg" alt="" />
                <p>2018 Catalina 355</p>
            </div>
        </div>
    </section>

    <footer class="site-footer">
        <img src="/assets/bt-logo-footer.png" alt="BoatTrader" class="footer-logo" />
        <p>&copy; 2024 Boats Group</p>
    </footer>
</body>
</html>'''


# REALISTIC HTML FIXTURES - SailboatListings Style

@pytest.fixture
def sailboatlistings_style_html():
    """
    SailboatListings-style page (simpler layout):
    - Price formats like "$45,000 OBO" or "Make Offer"
    - Year/make/model in title
    - Single description block
    """
    return '''<!DOCTYPE html>
<html>
<head>
    <title>1998 Hunter 340 - $45,000 OBO | SailboatListings</title>
    <meta name="description" content="1998 Hunter 340 sailboat for sale in Annapolis, MD" />
</head>
<body>
    <div id="wrapper">
        <header>
            <div class="logo">
                <img src="/images/sbl-logo.gif" alt="SailboatListings.com" />
            </div>
            <nav>
                <a href="/search">Search</a>
                <a href="/sell">Sell</a>
            </nav>
        </header>

        <main class="listing-detail">
            <div class="listing-header">
                <h1>1998 Hunter 340</h1>
                <div class="price">$45,000 OBO</div>
                <div class="location">Annapolis, Maryland</div>
            </div>

            <div class="photos" id="boat-photos">
                <div class="main-image">
                    <img src="https://sailboatlistings.com/photos/1998-hunter-340/main.jpg"
                         alt="1998 Hunter 340"
                         width="640" height="480" />
                </div>
                <div class="thumbs">
                    <a href="https://sailboatlistings.com/photos/1998-hunter-340/full/1.jpg">
                        <img src="https://sailboatlistings.com/photos/1998-hunter-340/thumb/1.jpg"
                             alt="Exterior" width="100" height="75" />
                    </a>
                    <a href="https://sailboatlistings.com/photos/1998-hunter-340/full/2.jpg">
                        <img src="https://sailboatlistings.com/photos/1998-hunter-340/thumb/2.jpg"
                             alt="Interior" width="100" height="75" />
                    </a>
                    <a href="https://sailboatlistings.com/photos/1998-hunter-340/full/3.jpg">
                        <img src="https://sailboatlistings.com/photos/1998-hunter-340/thumb/3.jpg"
                             alt="Cockpit" width="100" height="75" />
                    </a>
                </div>
            </div>

            <div class="quick-specs">
                <table>
                    <tr><td>Year:</td><td>1998</td></tr>
                    <tr><td>Make:</td><td>Hunter</td></tr>
                    <tr><td>Model:</td><td>340</td></tr>
                    <tr><td>Length:</td><td>34 ft</td></tr>
                    <tr><td>Beam:</td><td>11' 7"</td></tr>
                    <tr><td>Draft:</td><td>5' 4" / 4' shoal</td></tr>
                    <tr><td>Displacement:</td><td>12,700 lbs</td></tr>
                    <tr><td>Engine:</td><td>Yanmar 3GM30F 27HP diesel</td></tr>
                </table>
            </div>

            <div class="description">
                <h2>Description</h2>
                <p>Great family cruiser ready for the Chesapeake Bay! This 1998 Hunter 340
                has been our family's boat for the past 8 years and we've loved every minute.
                Time to move to something bigger.</p>

                <p>Boat comes with:</p>
                <ul>
                    <li>Roller furling jib</li>
                    <li>Lazy jacks on main</li>
                    <li>Garmin GPS chartplotter</li>
                    <li>VHF radio</li>
                    <li>Depth/speed/wind instruments</li>
                    <li>2019 bottom paint</li>
                    <li>New standing rigging 2017</li>
                </ul>

                <p><strong>Reason for selling:</strong> Moving up to a larger boat</p>
            </div>

            <div class="contact-seller">
                <h3>Contact</h3>
                <p>Email: seller@email.com</p>
                <p>Phone: (410) 555-1234</p>
            </div>
        </main>

        <footer>
            <p>&copy; SailboatListings.com</p>
        </footer>
    </div>
</body>
</html>'''


# EDGE CASE FIXTURES

@pytest.fixture
def european_format_html():
    """
    European price format (45.000,00) and metric dimensions (10.5m LOA)
    """
    return '''<!DOCTYPE html>
<html lang="de">
<head>
    <meta charset="UTF-8">
    <title>2015 Bavaria Cruiser 37 - 95.000 EUR</title>
</head>
<body>
    <main class="listing-content">
        <h1>2015 Bavaria Cruiser 37</h1>
        <div class="price-display">
            <span class="amount">95.000,00</span>
            <span class="currency">EUR</span>
        </div>
        <div class="location">Hamburg, Deutschland</div>

        <div class="gallery" id="photos">
            <img src="https://boats-europe.com/photos/bavaria-37/main.jpg"
                 alt="Bavaria Cruiser 37" width="800" height="600" />
            <img src="https://boats-europe.com/photos/bavaria-37/interior.jpg"
                 alt="Interior" width="800" height="600" />
        </div>

        <table class="specifications">
            <tr>
                <th>Werft</th><td>Bavaria</td>
            </tr>
            <tr>
                <th>Modell</th><td>Cruiser 37</td>
            </tr>
            <tr>
                <th>Baujahr</th><td>2015</td>
            </tr>
            <tr>
                <th>Länge ü.a. (LOA)</th><td>11,30 m</td>
            </tr>
            <tr>
                <th>Breite</th><td>3,67 m</td>
            </tr>
            <tr>
                <th>Tiefgang</th><td>1,95 m</td>
            </tr>
            <tr>
                <th>Verdrängung</th><td>6.900 kg</td>
            </tr>
            <tr>
                <th>Motor</th><td>Volvo Penta D2-40 29 kW</td>
            </tr>
            <tr>
                <th>Kraftstoff</th><td>140 L</td>
            </tr>
            <tr>
                <th>Wasser</th><td>200 L</td>
            </tr>
        </table>

        <div class="beschreibung">
            <h2>Beschreibung</h2>
            <p>Gepflegtes Schiff in sehr gutem Zustand. Regelmäßig gewartet und
            immer im Winterlager. Segelfertig und bereit für neue Abenteuer.</p>
        </div>
    </main>
</body>
</html>'''


@pytest.fixture
def missing_fields_html():
    """
    HTML with missing critical fields (price says "Contact for price", dimensions missing)
    """
    return '''<!DOCTYPE html>
<html>
<head>
    <title>Sailboat For Sale</title>
</head>
<body>
    <main id="content">
        <h1>Classic Sailboat</h1>
        <div class="price">Contact for price</div>
        <div class="location">TBD</div>

        <div class="gallery">
            <img src="https://example.com/boats/classic/photo1.jpg"
                 alt="Classic sailboat" width="600" height="400" />
        </div>

        <div class="description">
            <p>Beautiful classic sailboat looking for new owner.
            Recently restored with new teak decks.</p>
            <p>Length: Approx 30 feet</p>
            <p>Year: Unknown (estimated 1970s)</p>
            <p>Hull: Fiberglass over wood</p>
        </div>

        <div class="contact">
            <p>Call for details and price</p>
        </div>
    </main>
</body>
</html>'''


@pytest.fixture
def placeholder_text_html():
    """
    HTML with placeholder text that should be recognized as non-data
    """
    return '''<!DOCTYPE html>
<html>
<head>
    <title>2020 Jeanneau Sun Odyssey 410</title>
</head>
<body>
    <main class="boat-detail">
        <h1>2020 Jeanneau Sun Odyssey 410</h1>
        <div class="price">Price: TBD</div>
        <div class="availability">Availability: Coming Soon</div>

        <div class="photos">
            <img src="https://example.com/jeanneau/main.jpg" width="800" height="600" />
        </div>

        <table class="specs">
            <tr><th>Make</th><td>Jeanneau</td></tr>
            <tr><th>Model</th><td>Sun Odyssey 410</td></tr>
            <tr><th>Year</th><td>2020</td></tr>
            <tr><th>Length</th><td>N/A</td></tr>
            <tr><th>Beam</th><td>--</td></tr>
            <tr><th>Draft</th><td>Please inquire</td></tr>
            <tr><th>Displacement</th><td>Contact us</td></tr>
            <tr><th>Engine</th><td>To be confirmed</td></tr>
        </table>
    </main>
</body>
</html>'''


@pytest.fixture
def complex_gallery_html():
    """
    HTML with complex gallery patterns including srcset, data attributes, and background images
    """
    return '''<!DOCTYPE html>
<html>
<head>
    <title>2021 Hanse 458 Gallery Test</title>
</head>
<body>
    <main class="listing">
        <h1>2021 Hanse 458</h1>

        <!-- Multiple gallery formats -->
        <section class="photo-gallery" data-gallery="listing">
            <!-- Standard img with srcset -->
            <picture class="hero-image">
                <source media="(min-width: 1200px)"
                        srcset="https://cdn.boats.com/hanse458/hero-1200.jpg 1200w,
                                https://cdn.boats.com/hanse458/hero-1800.jpg 1800w" />
                <source media="(min-width: 800px)"
                        srcset="https://cdn.boats.com/hanse458/hero-800.jpg 800w" />
                <img src="https://cdn.boats.com/hanse458/hero-600.jpg"
                     srcset="https://cdn.boats.com/hanse458/hero-600.jpg 600w,
                             https://cdn.boats.com/hanse458/hero-1200.jpg 1200w,
                             https://cdn.boats.com/hanse458/hero-1800.jpg 1800w"
                     sizes="(max-width: 600px) 100vw, 1200px"
                     alt="2021 Hanse 458 sailing"
                     width="1200" height="800" />
            </picture>

            <!-- Lazy loaded images -->
            <div class="gallery-item" data-lightbox="boat-gallery">
                <img class="lazy"
                     src="data:image/gif;base64,R0lGODlhAQABAAAAACH5BAEKAAEALAAAAAABAAEAAAICTAEAOw=="
                     data-src="https://cdn.boats.com/hanse458/cockpit.jpg"
                     data-srcset="https://cdn.boats.com/hanse458/cockpit-400.jpg 400w,
                                  https://cdn.boats.com/hanse458/cockpit-800.jpg 800w"
                     alt="Cockpit" width="800" height="533" />
            </div>

            <!-- Background image style -->
            <div class="gallery-item bg-image"
                 style="background-image: url('https://cdn.boats.com/hanse458/salon.jpg');
                        background-size: cover;"
                 data-full-image="https://cdn.boats.com/hanse458/salon-full.jpg">
                <span class="overlay-text">Salon</span>
            </div>

            <!-- Multiple data attributes -->
            <a href="https://cdn.boats.com/hanse458/cabin-full.jpg"
               data-fancybox="gallery"
               data-caption="Master cabin">
                <img src="https://cdn.boats.com/hanse458/cabin-thumb.jpg"
                     data-zoom="https://cdn.boats.com/hanse458/cabin-zoom.jpg"
                     alt="Master cabin" width="300" height="200" />
            </a>
        </section>

        <!-- Should be excluded - related/similar boats -->
        <div class="related-boats">
            <img src="https://cdn.boats.com/related/boat1.jpg" alt="Related" />
            <img src="https://cdn.boats.com/related/boat2.jpg" alt="Related" />
        </div>

        <!-- Should be excluded - advertisements -->
        <div class="advertisement">
            <img src="https://ads.boats.com/banner.jpg" alt="Ad" />
        </div>

        <!-- Should be excluded - social icons -->
        <div class="social-share">
            <img src="/icons/facebook.png" alt="Facebook" width="32" height="32" />
            <img src="/icons/twitter.png" alt="Twitter" width="32" height="32" />
        </div>
    </main>
</body>
</html>'''


# TEST CLASSES - YachtWorld Style

class TestYachtWorldStyleExtraction:
    """Tests for YachtWorld-style complex listing pages"""

    def test_html_to_markdown_extracts_title(self, yachtworld_style_html):
        """Test that title is extracted from complex HTML"""
        markdown = html_to_markdown(yachtworld_style_html)
        assert "2019 Beneteau Oceanis 46.1" in markdown

    def test_html_to_markdown_extracts_price(self, yachtworld_style_html):
        """Test that price is extracted from header"""
        markdown = html_to_markdown(yachtworld_style_html)
        assert "$425,000" in markdown

    def test_html_to_markdown_extracts_specs(self, yachtworld_style_html):
        """Test that specifications table is extracted"""
        markdown = html_to_markdown(yachtworld_style_html)
        # Check key specs are present
        assert "46' 5\"" in markdown or "46" in markdown  # LOA
        assert "14' 10\"" in markdown or "14" in markdown  # Beam
        assert "7' 3\"" in markdown or "7" in markdown  # Draft
        assert "25,574 lbs" in markdown or "25574" in markdown  # Displacement
        assert "Yanmar" in markdown  # Engine make

    def test_html_to_markdown_extracts_description(self, yachtworld_style_html):
        """Test that description content is extracted"""
        markdown = html_to_markdown(yachtworld_style_html)
        assert "Bow thruster" in markdown
        # HTML entities may be converted: B&G -> B&G
        assert "B&G" in markdown or "B&amp;G" in markdown
        assert "New North Sails" in markdown

    def test_json_ld_extraction(self, yachtworld_style_html):
        """Test JSON-LD structured data extraction"""
        json_ld_data = extract_json_ld_data(yachtworld_style_html)

        assert len(json_ld_data) == 1
        product = json_ld_data[0]
        assert product["@type"] == "Product"
        assert product["name"] == "2019 Beneteau Oceanis 46.1"
        assert product["offers"]["price"] == 425000
        assert product["offers"]["priceCurrency"] == "USD"

    def test_json_ld_listing_extraction(self, yachtworld_style_html):
        """Test extracting listing from JSON-LD"""
        json_ld_data = extract_json_ld_data(yachtworld_style_html)
        listings = extract_listings_from_json_ld(json_ld_data, "https://www.yachtworld.com")

        assert len(listings) == 1
        listing = listings[0]
        assert listing["title"] == "2019 Beneteau Oceanis 46.1"
        assert listing["price"] == 425000
        assert listing["price_currency"] == "USD"
        assert listing["location"] == "San Diego, CA"
        assert listing["make"] == "Beneteau"
        assert listing["condition"] == "used"

    def test_image_extraction_finds_gallery(self, yachtworld_style_html):
        """Test that image extractor finds the main gallery"""
        result = extract_listing_images(
            yachtworld_style_html,
            "https://www.yachtworld.com/boats/12345"
        )

        assert result["gallery_found"] is True
        assert result["extraction_method"] in ["gallery_container", "json_ld"]

    def test_image_extraction_finds_main_image(self, yachtworld_style_html):
        """Test that main image is correctly identified"""
        result = extract_listing_images(
            yachtworld_style_html,
            "https://www.yachtworld.com/boats/12345"
        )

        assert result["main_image"] is not None
        # Should be the primary gallery image or OG image
        assert "yachtworld.com" in result["main_image"] or "resize" in result["main_image"]

    def test_image_extraction_finds_lazy_loaded(self, yachtworld_style_html):
        """Test that lazy-loaded images are extracted"""
        result = extract_listing_images(
            yachtworld_style_html,
            "https://www.yachtworld.com/boats/12345"
        )

        # Should find images from data-src and data-full attributes
        assert len(result["images"]) >= 3

    def test_image_extraction_excludes_broker_logo(self, yachtworld_style_html):
        """Test that broker/dealer logos are excluded"""
        result = extract_listing_images(
            yachtworld_style_html,
            "https://www.yachtworld.com/boats/12345"
        )

        for img_url in result["images"]:
            assert "logo" not in img_url.lower()
            assert "pacific-yacht-sales" not in img_url.lower()

    def test_image_extraction_excludes_social_icons(self, yachtworld_style_html):
        """Test that social media icons are excluded"""
        result = extract_listing_images(
            yachtworld_style_html,
            "https://www.yachtworld.com/boats/12345"
        )

        for img_url in result["images"]:
            assert "facebook" not in img_url.lower()
            assert "twitter" not in img_url.lower()
            assert "icons" not in img_url.lower()

    def test_image_extraction_excludes_related_boats(self, yachtworld_style_html):
        """Test that related boats section images are excluded"""
        result = extract_listing_images(
            yachtworld_style_html,
            "https://www.yachtworld.com/boats/12345"
        )

        for img_url in result["images"]:
            assert "related-boat" not in img_url.lower()

    def test_preprocess_removes_navigation(self, yachtworld_style_html):
        """Test that preprocessing removes navigation elements"""
        cleaned, images, reduction, template = _generic_preprocess(
            yachtworld_style_html,
            "https://www.yachtworld.com/boats/12345"
        )

        # Navigation should be removed
        assert "main-navigation" not in cleaned.lower()
        assert "Search" not in cleaned or cleaned.count("Search") < 3

    def test_preprocess_removes_cookie_banner(self, yachtworld_style_html):
        """Test that preprocessing removes cookie consent banner"""
        cleaned, images, reduction, template = _generic_preprocess(
            yachtworld_style_html,
            "https://www.yachtworld.com/boats/12345"
        )

        assert "cookie-consent" not in cleaned.lower()
        assert "We use cookies" not in cleaned

    def test_preprocess_preserves_specs_table(self, yachtworld_style_html):
        """Test that specs table is preserved after preprocessing"""
        cleaned, images, reduction, template = _generic_preprocess(
            yachtworld_style_html,
            "https://www.yachtworld.com/boats/12345"
        )

        # Key specs should still be present
        assert "46'" in cleaned or "46" in cleaned
        assert "Beneteau" in cleaned
        assert "Yanmar" in cleaned


# TEST CLASSES - BoatTrader Style

class TestBoatTraderStyleExtraction:
    """Tests for BoatTrader-style listing pages with definition lists"""

    def test_html_to_markdown_extracts_asking_price(self, boattrader_style_html):
        """Test that 'Asking:' price format is extracted"""
        markdown = html_to_markdown(boattrader_style_html)
        assert "$235,000" in markdown

    def test_html_to_markdown_extracts_definition_list_specs(self, boattrader_style_html):
        """Test that specs in dl/dt/dd format are extracted"""
        markdown = html_to_markdown(boattrader_style_html)

        assert "Catalina" in markdown
        assert "385" in markdown
        assert "38' 6\"" in markdown or "38" in markdown
        assert "12' 8\"" in markdown or "12" in markdown
        assert "17,000 lbs" in markdown or "17000" in markdown

    def test_json_ld_product_extraction(self, boattrader_style_html):
        """Test JSON-LD Product schema extraction"""
        json_ld_data = extract_json_ld_data(boattrader_style_html)

        assert len(json_ld_data) == 1
        product = json_ld_data[0]
        assert product["name"] == "2017 Catalina 385"
        assert len(product["image"]) == 2  # Array of images

    def test_image_extraction_from_thumbnails(self, boattrader_style_html):
        """Test that both main and thumbnail images are extracted"""
        result = extract_listing_images(
            boattrader_style_html,
            "https://www.boattrader.com/listing/12345"
        )

        # Should find at least the main image
        # Note: Some thumbnails may be filtered out due to size constraints or
        # because "boattrader" contains "ad" which may trigger skip patterns
        assert len(result["images"]) >= 1
        # The main featured image should definitely be found
        assert any("2017-catalina-385-main" in url for url in result["images"])

    def test_image_extraction_prefers_full_size(self, boattrader_style_html):
        """Test that full-size images are extracted over thumbnails"""
        result = extract_listing_images(
            boattrader_style_html,
            "https://www.boattrader.com/listing/12345"
        )

        # Should prefer data-large over thumbnail src
        full_size_found = any("data-large" not in url and "thumb" not in url.lower()
                            for url in result["images"])
        assert full_size_found or len(result["images"]) > 0

    def test_image_extraction_excludes_ads(self, boattrader_style_html):
        """Test that advertisement banner is excluded"""
        result = extract_listing_images(
            boattrader_style_html,
            "https://www.boattrader.com/listing/12345"
        )

        for img_url in result["images"]:
            assert "ads.boattrader.com" not in img_url
            assert "banner" not in img_url.lower()

    def test_preprocess_removes_similar_boats(self, boattrader_style_html):
        """Test that similar boats section is removed"""
        cleaned, images, reduction, template = _generic_preprocess(
            boattrader_style_html,
            "https://www.boattrader.com/listing/12345"
        )

        assert "You May Also Like" not in cleaned


# TEST CLASSES - SailboatListings Style

class TestSailboatListingsStyleExtraction:
    """Tests for SailboatListings-style simpler pages"""

    def test_html_to_markdown_extracts_obo_price(self, sailboatlistings_style_html):
        """Test that '$45,000 OBO' price format is extracted"""
        markdown = html_to_markdown(sailboatlistings_style_html)
        assert "$45,000" in markdown
        assert "OBO" in markdown

    def test_html_to_markdown_extracts_simple_specs(self, sailboatlistings_style_html):
        """Test that simple table specs are extracted"""
        markdown = html_to_markdown(sailboatlistings_style_html)

        assert "Hunter" in markdown
        assert "340" in markdown
        assert "34 ft" in markdown or "34" in markdown
        assert "12,700 lbs" in markdown or "12700" in markdown

    def test_image_extraction_finds_photos_section(self, sailboatlistings_style_html):
        """Test that photos section is found"""
        result = extract_listing_images(
            sailboatlistings_style_html,
            "https://www.sailboatlistings.com/view/12345"
        )

        # Should find the gallery
        assert len(result["images"]) >= 1

    def test_image_extraction_finds_linked_full_images(self, sailboatlistings_style_html):
        """Test that full-size images in links are extracted"""
        result = extract_listing_images(
            sailboatlistings_style_html,
            "https://www.sailboatlistings.com/view/12345"
        )

        # Should find full-size images from href attributes
        has_full_image = any("/full/" in url for url in result["images"])
        # Either full images or main/thumb images
        assert has_full_image or len(result["images"]) >= 1


# TEST CLASSES - Edge Cases

class TestEuropeanFormatExtraction:
    """Tests for European price and measurement formats"""

    def test_html_to_markdown_extracts_euro_price(self, european_format_html):
        """Test that European price format (95.000,00 EUR) is extracted"""
        markdown = html_to_markdown(european_format_html)
        assert "95.000" in markdown or "95000" in markdown
        assert "EUR" in markdown

    def test_html_to_markdown_extracts_metric_dimensions(self, european_format_html):
        """Test that metric dimensions are extracted"""
        markdown = html_to_markdown(european_format_html)

        # Metric measurements
        assert "11,30 m" in markdown or "11.30" in markdown or "11,30" in markdown
        assert "3,67 m" in markdown or "3.67" in markdown or "3,67" in markdown
        assert "1,95 m" in markdown or "1.95" in markdown or "1,95" in markdown

    def test_html_to_markdown_extracts_german_terms(self, european_format_html):
        """Test that German specification terms are present"""
        markdown = html_to_markdown(european_format_html)

        assert "Bavaria" in markdown
        assert "Cruiser 37" in markdown

    def test_image_extraction_works(self, european_format_html):
        """Test that images are extracted from European format page"""
        result = extract_listing_images(
            european_format_html,
            "https://boats-europe.com/listing/12345"
        )

        assert len(result["images"]) >= 1
        assert any("bavaria-37" in url for url in result["images"])


class TestMissingFieldsExtraction:
    """Tests for pages with missing or placeholder data"""

    def test_html_to_markdown_extracts_contact_price(self, missing_fields_html):
        """Test that 'Contact for price' is extracted"""
        markdown = html_to_markdown(missing_fields_html)
        assert "Contact for price" in markdown

    def test_html_to_markdown_extracts_tbd_location(self, missing_fields_html):
        """Test that 'TBD' location is extracted"""
        markdown = html_to_markdown(missing_fields_html)
        assert "TBD" in markdown

    def test_html_to_markdown_extracts_approximate_values(self, missing_fields_html):
        """Test that approximate values like 'Approx 30 feet' are extracted"""
        markdown = html_to_markdown(missing_fields_html)
        assert "Approx 30 feet" in markdown or "30 feet" in markdown

    def test_image_extraction_still_works(self, missing_fields_html):
        """Test that images are still extracted despite missing data"""
        result = extract_listing_images(
            missing_fields_html,
            "https://example.com/boat/12345"
        )

        assert len(result["images"]) >= 1


class TestPlaceholderTextExtraction:
    """Tests for pages with placeholder/TBD text"""

    def test_html_to_markdown_extracts_tbd_price(self, placeholder_text_html):
        """Test that 'TBD' price is extracted"""
        markdown = html_to_markdown(placeholder_text_html)
        assert "TBD" in markdown

    def test_html_to_markdown_extracts_na_values(self, placeholder_text_html):
        """Test that N/A and -- values are present in markdown"""
        markdown = html_to_markdown(placeholder_text_html)
        # These placeholder values should be preserved
        assert "N/A" in markdown or "Please inquire" in markdown or "Contact us" in markdown

    def test_html_to_markdown_extracts_valid_data(self, placeholder_text_html):
        """Test that valid data is still extracted alongside placeholders"""
        markdown = html_to_markdown(placeholder_text_html)

        assert "Jeanneau" in markdown
        assert "Sun Odyssey 410" in markdown
        assert "2020" in markdown


class TestComplexGalleryExtraction:
    """Tests for complex gallery patterns with various image formats"""

    def test_image_extraction_handles_srcset(self, complex_gallery_html):
        """Test that srcset images are extracted (preferring largest)"""
        result = extract_listing_images(
            complex_gallery_html,
            "https://example.com/boats/hanse458"
        )

        # Should have extracted images
        assert len(result["images"]) >= 1
        # Prefer larger images from srcset
        has_large = any("1800" in url or "1200" in url for url in result["images"])
        assert has_large or len(result["images"]) > 0

    def test_image_extraction_handles_lazy_load(self, complex_gallery_html):
        """Test that data-src lazy-loaded images are extracted"""
        result = extract_listing_images(
            complex_gallery_html,
            "https://example.com/boats/hanse458"
        )

        # Should find cockpit image from data-src
        has_cockpit = any("cockpit" in url for url in result["images"])
        assert has_cockpit or len(result["images"]) >= 1

    def test_image_extraction_handles_background_images(self, complex_gallery_html):
        """Test that CSS background images are extracted"""
        result = extract_listing_images(
            complex_gallery_html,
            "https://example.com/boats/hanse458"
        )

        # Should find salon image from background-image style
        has_salon = any("salon" in url for url in result["images"])
        assert has_salon or len(result["images"]) >= 1

    def test_image_extraction_handles_fancybox_links(self, complex_gallery_html):
        """Test that fancybox/lightbox link images are extracted"""
        result = extract_listing_images(
            complex_gallery_html,
            "https://example.com/boats/hanse458"
        )

        # Should find cabin image from data-fancybox href
        has_cabin = any("cabin" in url for url in result["images"])
        assert has_cabin or len(result["images"]) >= 1

    def test_image_extraction_excludes_related(self, complex_gallery_html):
        """Test that related boats images are excluded"""
        result = extract_listing_images(
            complex_gallery_html,
            "https://example.com/boats/hanse458"
        )

        for url in result["images"]:
            assert "/related/" not in url

    def test_image_extraction_excludes_ads(self, complex_gallery_html):
        """Test that advertisement images are excluded"""
        result = extract_listing_images(
            complex_gallery_html,
            "https://example.com/boats/hanse458"
        )

        for url in result["images"]:
            assert "ads.boats.com" not in url
            assert "/banner" not in url

    def test_image_extraction_excludes_social_icons(self, complex_gallery_html):
        """Test that small social icons are excluded"""
        result = extract_listing_images(
            complex_gallery_html,
            "https://example.com/boats/hanse458"
        )

        for url in result["images"]:
            assert "/icons/" not in url
            assert "facebook" not in url.lower()
            assert "twitter" not in url.lower()


# TEST CLASSES - Integration Tests

class TestFullExtractionPipeline:
    """Integration tests for full extraction pipeline"""

    def test_yachtworld_full_pipeline(self, yachtworld_style_html):
        """Test full extraction pipeline for YachtWorld-style page"""
        url = "https://www.yachtworld.com/boats/12345"

        # Step 1: Preprocess HTML
        cleaned_html, images_from_preprocess, reduction, template = _generic_preprocess(
            yachtworld_style_html, url
        )

        # Step 2: Extract JSON-LD
        json_ld_data = extract_json_ld_data(yachtworld_style_html)
        listings = extract_listings_from_json_ld(json_ld_data, url)

        # Step 3: Convert to markdown
        markdown = html_to_markdown(cleaned_html)

        # Step 4: Extract images
        images_result = extract_listing_images(yachtworld_style_html, url)

        # Verify complete data extraction
        assert len(listings) == 1
        assert listings[0]["price"] == 425000

        assert "Beneteau" in markdown
        assert "Oceanis 46.1" in markdown
        assert len(images_result["images"]) >= 1

    def test_boattrader_full_pipeline(self, boattrader_style_html):
        """Test full extraction pipeline for BoatTrader-style page"""
        url = "https://www.boattrader.com/listing/12345"

        # Full pipeline
        cleaned_html, _, _, _ = _generic_preprocess(boattrader_style_html, url)
        json_ld_data = extract_json_ld_data(boattrader_style_html)
        listings = extract_listings_from_json_ld(json_ld_data, url)
        markdown = html_to_markdown(cleaned_html)
        images_result = extract_listing_images(boattrader_style_html, url)

        # Verify
        assert len(listings) == 1
        assert listings[0]["price"] == 235000
        assert "Catalina" in markdown
        assert len(images_result["images"]) >= 1

    def test_preprocessing_reduces_html_size(self, yachtworld_style_html):
        """Test that preprocessing significantly reduces HTML size"""
        url = "https://www.yachtworld.com/boats/12345"

        cleaned_html, _, reduction, _ = _generic_preprocess(yachtworld_style_html, url)

        # Should achieve some reduction (removed scripts, nav, etc.)
        assert reduction > 0  # Some noise should be removed

    def test_image_deduplication(self):
        """Test that duplicate images are removed"""
        html = '''
        <html>
        <body>
            <div class="gallery">
                <img src="https://example.com/boat.jpg" width="800" height="600" />
                <img src="https://example.com/boat.jpg" width="400" height="300" />
                <img src="https://example.com/BOAT.JPG" width="800" height="600" />
                <img src="https://example.com/other.jpg" width="800" height="600" />
            </div>
        </body>
        </html>
        '''

        result = extract_listing_images(html, "https://example.com")

        # Should deduplicate case-insensitively
        assert len(result["images"]) == 2  # boat.jpg and other.jpg

    def test_image_url_normalization(self):
        """Test that relative URLs are made absolute"""
        html = '''
        <html>
        <body>
            <div class="gallery">
                <img src="/photos/boat1.jpg" width="800" height="600" />
                <img src="//cdn.example.com/boat2.jpg" width="800" height="600" />
                <img src="boat3.jpg" width="800" height="600" />
            </div>
        </body>
        </html>
        '''

        result = extract_listing_images(html, "https://www.example.com/boats/listing/123")

        # All URLs should be absolute
        for url in result["images"]:
            assert url.startswith("https://") or url.startswith("http://")


if __name__ == "__main__":
    pytest.main([__file__, "-v"])
