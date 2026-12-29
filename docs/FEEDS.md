# SignalWatch feed directory

The Windows app includes **208 public feeds across 11 fields**. New libraries start with all of them enabled. The original 24 feeds carry a Core label. The [ranked recommendations](NEXT-100.md) cover the first 100 additions.

## Choose coverage

Use the [OPML subscription list](SignalWatch.opml) to import all 208 feeds into a compatible reader. Download the raw file and select it from the reader's import menu. The reader may contact all publishers as soon as the import finishes.

Open **Sources → Feed directory**. For an existing library, leave the filters clear and use **Add all** to add the missing feeds. The number on the button changes as you search or select a field. Check **Not added** before adding a group if you previously removed publishers. The command can restore removed feeds. It preserves disabled feeds, custom names, conditional request headers, personal feeds and the existing scan schedule.

Each addition initiates a check of the new sources unless another scan is already running. After an active scan finishes you can use **Scan now**. Use **Sources** to find a publisher by name or hostname and switch it off, or filter for unavailable and quiet feeds. On a metered network, consider a longer scan interval under Settings.

## What was checked

On December 29, 2026 UTC, the production collector accepted all 208 sources and returned 4,597 entries with 4,594 distinct article addresses. Each feed had at least one dated item in the preceding 30 days. The collector checks public HTTPS destinations, redirects, download limits and XML structure. The desktop app treats feed content as text. Publisher homepages can also be requested to discover public profile links. See the [privacy notice](../PRIVACY.md).

The check measures availability and link handling at one point in time. It cannot certify future content, publisher accuracy or the safety of external websites. Some publishers syndicate stories from other outlets. Story counts and cross-publisher agreement are signals to investigate. Always verify the visible host before opening a story externally.

Run the full feed check from the repository root with the .NET 10 SDK. It contacts all publishers. The standard offline suite works without the two switches after restoring dependencies.

```powershell
dotnet run --project verification/feeds -c Release -- --live --require-all
```

## Browse by field

- **AI & autonomy** · 10 feeds
- **Biosecurity** · 8 feeds
- **Critical infrastructure** · 28 feeds
- **Cybersecurity** · 17 feeds
- **Economic security** · 11 feeds
- **Emerging tech** · 30 feeds
- **Hardware** · 31 feeds
- **Identity & privacy** · 18 feeds
- **Policy & trust** · 23 feeds
- **Public health** · 12 feeds
- **Software & cloud** · 20 feeds

Each publisher name below links to its feed. Directory numbers identify additions. Within each field the names are sorted alphabetically.

## AI & autonomy

| Publisher | Directory | Coverage |
| --- | --- | --- |
| [Google DeepMind](https://deepmind.google/blog/rss.xml) | 28 | Adds direct announcements on AI research, model capabilities and evaluations. |
| [Hugging Face Blog](https://huggingface.co/blog/feed.xml) | 40 | Tracks open models, evaluation practices and the AI developer ecosystem. |
| [i-SCOOP](https://www.i-scoop.eu/feed/) | 162 | Covers enterprise AI products, agent platforms and model availability. |
| [Interconnects](https://www.interconnects.ai/feed) | 48 | Adds independent commentary on AI development and model release strategies. |
| [Latent Space](https://www.latent.space/feed) | 154 | Brings interviews with AI engineers and discussion of changing model capabilities. |
| [One Useful Thing](https://www.oneusefulthing.org/feed) | 82 | Examines how workplaces and educational institutions adopt AI. |
| [OpenAI News](https://openai.com/news/rss.xml) | 22 | Provides first-party model announcements, evaluations and policy updates. |
| [Raspberry Pi Foundation](https://www.raspberrypi.org/blog/feed/) | 183 | Adds computer science education and AI literacy research from the charity. |
| [Simon Willison’s Weblog](https://simonwillison.net/atom/everything/) | 58 | Offers practical observations about AI tools, model limitations and developer adoption. |
| [The Robot Report](https://www.therobotreport.com/feed/) | 15 | Tracks commercial robots, automation deployments and company funding. |

## Biosecurity

| Publisher | Directory | Coverage |
| --- | --- | --- |
| [Africa CDC](https://africacdc.org/feed/) | 51 | Brings regional preparedness, health system capacity and public safety announcements into view. |
| [ECDC](https://www.ecdc.europa.eu/en/taxonomy/term/1307/feed) | Core | Reports European public health developments and surveillance updates. |
| [Health Policy Watch](https://healthpolicy-watch.news/feed/) | 9 | Connects public health preparedness with international agreements and funding. |
| [Pan American Health Organization](https://www.paho.org/en/rss.xml) | 39 | Provides regional public health updates and preparedness priorities in the Americas. |
| [ScienceDaily · Infectious diseases](https://www.sciencedaily.com/rss/health_medicine/infectious_diseases.xml) | Core | Highlights recent infectious disease research for a general audience. |
| [STAT](https://www.statnews.com/feed/) | Core | Connects developments in health, science, business and public policy. |
| [UK Health Security Agency](https://www.gov.uk/government/organisations/uk-health-security-agency.atom) | Core | Publishes UK public health notices and preparedness announcements. |
| [US FDA Press Announcements](https://www.fda.gov/about-fda/contact-fda/stay-informed/rss-feeds/press-releases/rss.xml) | 30 | Flags regulatory decisions, product safety issues and public health actions. |

## Critical infrastructure

| Publisher | Directory | Coverage |
| --- | --- | --- |
| [APNIC Blog](https://blog.apnic.net/feed/) | 29 | Provides an Asia-Pacific perspective on connectivity and Internet governance. |
| [Canary Media](https://www.canarymedia.com/feed) | 36 | Shows which energy projects and storage technologies progress into deployment. |
| [Carbon Brief](https://www.carbonbrief.org/feed/) | 63 | Adds evidence and policy context for climate risks to essential systems. |
| [Clean Energy Wire](https://www.cleanenergywire.org/rss.xml) | 116 | Explains developments in German and European energy policy and infrastructure. |
| [Cloudflare](https://blog.cloudflare.com/rss/) | Core | Shares internet availability, infrastructure trends and product announcements. |
| [Data Center Dynamics](https://www.datacenterdynamics.com/en/rss/) | Core | Covers data center capacity, energy use and infrastructure planning. |
| [Data Center Knowledge](https://www.datacenterknowledge.com/rss.xml) | 24 | Connects AI capacity growth to cooling, power and data center investment. |
| [Energy Storage News](https://www.energy-storage.news/feed/) | 57 | Tracks battery deployments, power reserves and electricity storage policy. |
| [Fierce Network](https://www.fierce-network.com/rss/xml) | 163 | Adds industry reporting on mobile infrastructure, broadband policy and satellite connectivity. |
| [GSMA Newsroom](https://www.gsma.com/newsroom/feed/) | 111 | Covers mobile connectivity, industry initiatives and communications policy. |
| [InsideEVs](https://insideevs.com/rss/news/all/) | 170 | Follows electric vehicle production, charging networks and battery performance. |
| [International Telecommunication Union](https://www.itu.int/hub/feed/) | 109 | Highlights telecommunications standards, spectrum coordination and global connectivity. |
| [ISPreview](https://www.ispreview.co.uk/index.php/feed) | 151 | Reports on broadband competition, connectivity incidents and UK fiber rollouts. |
| [Light Reading](https://www.lightreading.com/rss.xml) | 76 | Connects carrier investment, network upgrades and telecom supply chains. |
| [Mobile World Live](https://www.mobileworldlive.com/feed/) | 99 | Follows mobile networks, spectrum policy and operator partnerships. |
| [NGMN Alliance](https://www.ngmn.org/feed) | 110 | Tracks mobile operators’ priorities for network resilience and next-generation infrastructure. |
| [POWER Magazine](https://www.powermag.com/feed/) | 92 | Adds generation equipment, grid capacity and electricity reliability reporting. |
| [pv magazine International](https://www.pv-magazine.com/feed/) | 155 | Connects solar deployment, grid investment and equipment supply with energy policy. |
| [Railway Gazette International](https://www.railwaygazette.com/rss) | 118 | Covers global rail investment, operations and digital modernization. |
| [RCR Wireless News](https://www.rcrwireless.com/feed) | 157 | Follows telecom equipment vendors, carrier infrastructure and wireless network investment. |
| [Renewable Energy World](https://www.renewableenergyworld.com/feed/) | 171 | Covers grid modernization and integration of renewable energy. |
| [RenewEconomy](https://reneweconomy.com.au/feed/) | 117 | Tracks Australia’s electricity grid, renewable generation and battery storage. |
| [RIPE Labs](https://labs.ripe.net/rss/) | 18 | Adds evidence about network health from Internet measurement specialists. |
| [Smart Cities Dive](https://www.smartcitiesdive.com/feeds/news/) | 71 | Shows where cities are investing in digital services and resilient infrastructure. |
| [Solar Power World](https://www.solarpowerworldonline.com/feed/) | 176 | Follows solar equipment providers, installations and energy storage projects. |
| [Transportation Today](https://transportationtodaynews.com/feed/) | 86 | Flags public investment and policy changes in US transportation networks. |
| [US Department of Energy News](https://www.energy.gov/rss/energygov/2193718) | 114 | Tracks US grid reliability, energy investment and industrial infrastructure policy. |
| [Utility Dive](https://www.utilitydive.com/feeds/news/) | Core | Explains power grid trends, resilience and utility investments. |

## Cybersecurity

| Publisher | Directory | Coverage |
| --- | --- | --- |
| [BleepingComputer](https://www.bleepingcomputer.com/feed/) | Core | Reports on security incidents, privacy and protective software updates. |
| [CISA News](https://www.cisa.gov/news.xml) | 2 | Provides first-party US agency announcements on resilience and public safety. |
| [CyberScoop](https://cyberscoop.com/feed/) | 1 | Connects major incidents to government decisions and public spending. |
| [Cybersecurity Dive](https://www.cybersecuritydive.com/feeds/news/) | 8 | Follows security budgets, business disruptions and board-level responses. |
| [Infosecurity Magazine](https://www.infosecurity-magazine.com/rss/news/) | 41 | Provides frequent reporting on incidents, workforce trends and security governance. |
| [KrebsOnSecurity](https://krebsonsecurity.com/feed/) | Core | Investigates online fraud, identity theft and the organizations affected. |
| [Let’s Encrypt](https://letsencrypt.org/feed.xml) | 140 | Tracks service announcements and changes affecting public HTTPS certificates. |
| [Malwarebytes Labs](https://www.malwarebytes.com/blog/feed) | 79 | Highlights consumer scams, fraud patterns and protective practices. |
| [Microsoft Security](https://www.microsoft.com/en-us/security/blog/feed/) | Core | Publishes Microsoft security announcements and defensive guidance. |
| [Schneier on Security](https://www.schneier.com/feed/atom/) | 25 | Adds a long-term perspective on public policy, security and trust. |
| [Security Magazine](https://www.securitymagazine.com/rss/15) | 152 | Highlights organizational risk, workforce readiness and security management. |
| [SecurityWeek](https://www.securityweek.com/feed/) | Core | Follows enterprise risk, security investments and incident response. |
| [The HIPAA Journal](https://www.hipaajournal.com/feed/) | 27 | Connects healthcare data incidents with privacy obligations and operational impact. |
| [The Record](https://therecord.media/feed) | Core | Covers international cyber policy and public impacts of incidents. |
| [Troy Hunt](https://www.troyhunt.com/rss/) | 75 | Provides firsthand perspectives on breach disclosure and consumer account safety. |
| [UK NCSC](https://www.ncsc.gov.uk/api/1/services/v1/news-rss-feed.xml) | Core | Shares official UK National Cyber Security Centre news and resilience guidance. |
| [WIRED Security](https://www.wired.com/feed/category/security/latest/rss) | 14 | Adds investigative context on trust, safety and the human impact of incidents. |

## Economic security

| Publisher | Directory | Coverage |
| --- | --- | --- |
| [Construction Dive](https://www.constructiondive.com/feeds/news/) | 158 | Adds construction project milestones, data center buildouts and contractor market conditions. |
| [ESG Today](https://www.esgtoday.com/feed/) | 165 | Tracks financing and reporting rules for climate technology and industrial transitions. |
| [Federal Reserve Press Releases](https://www.federalreserve.gov/feeds/press_all.xml) | 62 | Provides first-party financial policy decisions and banking oversight announcements. |
| [Financial Times Technology](https://www.ft.com/technology?format=rss) | 44 | Connects platform strategy, financing and geopolitical pressure on tech companies. |
| [FreightWaves](https://www.freightwaves.com/feed) | 47 | Flags logistics disruptions before they reach component buyers and manufacturers. |
| [Manufacturing Dive](https://www.manufacturingdive.com/feeds/news/) | 32 | Identifies factory investment, reshoring decisions and supply constraints. |
| [Payments Dive](https://www.paymentsdive.com/feeds/news/) | 77 | Covers payment infrastructure, fraud prevention and transaction policy. |
| [PV Tech](https://www.pv-tech.org/feed/) | 115 | Follows solar manufacturing capacity, component supply chains and industry investment. |
| [Supply Chain Dive](https://www.supplychaindive.com/feeds/news/) | Core | Follows logistics, procurement and changes in global trade. |
| [TechCabal](https://techcabal.com/feed/) | 53 | Covers African fintech, infrastructure and startup markets often missed elsewhere. |
| [US Securities and Exchange Commission](https://www.sec.gov/news/pressreleases.rss) | 23 | Flags market oversight actions and changes to corporate disclosure policy. |

## Emerging tech

| Publisher | Directory | Coverage |
| --- | --- | --- |
| [Ars Technica](https://arstechnica.com/feed/) | 5 | Adds detailed reporting across software, hardware, science and regulation. |
| [BBC News Technology](https://feeds.bbci.co.uk/news/technology/rss.xml) | 93 | Provides mainstream reporting to compare with specialist coverage of digital change. |
| [Berkeley News](https://news.berkeley.edu/feed/) | 127 | Adds university reporting on computing, environmental monitoring and public policy. |
| [Caltech News](https://www.caltech.edu/about/news/rss) | 126 | Follows science and engineering advances from Caltech researchers. |
| [CleanTechnica](https://cleantechnica.com/feed/) | 160 | Follows transport electrification, battery markets and clean technology deployment. |
| [Digital Trends](https://www.digitaltrends.com/feed/) | 168 | Adds consumer technology coverage and early impressions of connected devices. |
| [Engadget](https://www.engadget.com/rss.xml) | 98 | Provides hands-on consumer electronics coverage and launch availability. |
| [Google AI](https://blog.google/innovation-and-ai/technology/ai/rss/) | Core | Announces AI research and product updates from Google. |
| [Harvard Gazette](https://news.harvard.edu/gazette/feed/) | 130 | Highlights interdisciplinary research, including health, computing and climate. |
| [IEEE Spectrum](https://spectrum.ieee.org/feeds/feed.rss) | Core | Reports on engineering, semiconductors, robotics and energy systems. |
| [MIT News](https://news.mit.edu/rss/research) | Core | Highlights university research and early engineering applications. |
| [MIT Technology Review](https://www.technologyreview.com/feed/) | Core | Examines how emerging technologies affect industry and society. |
| [NASA](https://www.nasa.gov/feed/) | Core | Publishes space, satellite and Earth science mission updates. |
| [NIST](https://www.nist.gov/news-events/news/rss.xml) | Core | Provides standards, measurements and technology research from NIST. |
| [Quanta Magazine](https://www.quantamagazine.org/feed/) | 70 | Provides accessible background on foundational advances in computing and physics. |
| [Quantum Computing Report](https://quantumcomputingreport.com/feed/) | 52 | Tracks commercial quantum computing milestones, partnerships and investment. |
| [Rest of World](https://restofworld.org/feed/) | 7 | Shows how technology reaches markets outside major US and European hubs. |
| [Science Magazine News](https://www.science.org/rss/news_current.xml) | 49 | Brings research policy, institutional developments and scientific context together. |
| [Science News](https://www.sciencenews.org/feed/) | 124 | Brings science journalism on computing, materials, space and research findings. |
| [Spaceflight Now](https://www.spaceflightnow.com/feed/) | 161 | Tracks civil space missions, launch schedules and commercial satellite deployments. |
| [SpaceNews](https://spacenews.com/feed/) | 38 | Follows commercial space services, satellite policy and industry financing. |
| [Tech Xplore](https://techxplore.com/rss-feed/) | 141 | Highlights university research and early applications in computing, materials and robotics. |
| [The Planetary Society](https://www.planetary.org/rss/articles) | 164 | Provides a nonprofit perspective on civil space science, exploration funding and missions. |
| [The Quantum Insider](https://thequantuminsider.com/feed/) | 148 | Covers quantum industry investment, commercial partnerships and computing milestones. |
| [The Register](https://www.theregister.com/headlines.atom) | 3 | Tracks infrastructure failures and enterprise technology decisions across vendors. |
| [The Verge](https://www.theverge.com/rss/index.xml) | 87 | Connects consumer device launches with platform decisions and public reaction. |
| [Universe Today](https://www.universetoday.com/feed/) | 166 | Adds reporting on space observatories, planetary missions and new astronomy instruments. |
| [University of Cambridge News](https://www.cam.ac.uk/news/feed) | 128 | Follows university research, new ventures and technology commercialization. |
| [University of Michigan News](https://news.umich.edu/feed/) | 129 | Covers university research in transportation, energy and public health. |
| [US National Science Foundation](https://www.nsf.gov/rss/rss_www_news.xml) | 125 | Tracks public research investment and discoveries across engineering and science. |

## Hardware

| Publisher | Directory | Coverage |
| --- | --- | --- |
| [9to5Mac](https://9to5mac.com/feed/) | 174 | Follows Apple platform releases and accessory developments. |
| [All About Circuits](https://www.allaboutcircuits.com/rss/) | 156 | Tracks industrial sensors, test instruments and new connectivity components. |
| [Android Police](https://www.androidpolice.com/feed/) | 169 | Follows Android phones, platform changes and mobile services. |
| [Apple Newsroom](https://www.apple.com/newsroom/rss-feed.rss) | 133 | Supplies official Apple announcements on devices, software services and manufacturing. |
| [Arduino Blog](https://blog.arduino.cc/feed/) | 177 | Covers open hardware platforms, sensors and edge computing applications. |
| [Arm Newsroom](https://www.arm.com/blogs/blueprint/feed) | 132 | Follows processor platforms, mobile computing and on-device AI announcements. |
| [Bluetooth SIG](https://www.bluetooth.com/feed/) | 112 | Follows Bluetooth standards, interoperability and connected device adoption. |
| [CNX Software](https://www.cnx-software.com/feed/) | 61 | Surfaces embedded processors, connected devices and emerging low-power hardware. |
| [Connectivity Standards Alliance](https://csa-iot.org/feed/) | 182 | Tracks connected home standards, certification and interoperability. |
| [Digital Photography Review](https://www.dpreview.com/feeds/news.xml) | 134 | Tracks image sensors, camera technology and independent equipment reviews. |
| [EE Journal](https://www.eejournal.com/feed/) | 145 | Tracks new electronic components, semiconductor equipment and design industry partnerships. |
| [EE Times](https://www.eetimes.com/feed/) | 16 | Connects chip design, equipment supply and industrial investment. |
| [Electronics Weekly](https://www.electronicsweekly.com/feed/) | 73 | Adds component market reporting and European electronics industry news. |
| [Electronics-Lab](https://www.electronics-lab.com/feed/) | 150 | Surfaces new microcontrollers, memory modules, power electronics and compact computing boards. |
| [Embedded.com](https://www.embedded.com/feed/) | 142 | Tracks embedded processors, device platforms and industrial computing developments. |
| [Fairphone Blog](https://www.fairphone.com/en/feed/) | 100 | Adds a manufacturer’s perspective on modular hardware, repair and support lifetimes. |
| [iFixit News](https://www.ifixit.com/News/feed) | 43 | Adds repairability, parts availability and device longevity to product coverage. |
| [MedTech Dive](https://www.medtechdive.com/feeds/news/) | 19 | Links new medical devices with recalls, approvals and real-world adoption. |
| [Notebookcheck](https://www.notebookcheck.net/News.152.100.html?type=100) | 167 | Follows mobile chipsets, wearables and hardware availability across global markets. |
| [NVIDIA Blog](https://blogs.nvidia.com/feed/) | 66 | Shows announced accelerator platforms, industry partnerships and compute roadmaps. |
| [PCWorld](https://www.pcworld.com/feed) | 173 | Covers desktop computing, operating systems and hardware tests. |
| [Phoronix](https://www.phoronix.com/rss.php) | 55 | Checks real hardware performance and open-source driver support against vendor claims. |
| [Raspberry Pi News](https://www.raspberrypi.com/news/feed/) | 96 | Flags affordable computing platforms and hardware availability for prototyping. |
| [Road to VR](https://www.roadtovr.com/feed/) | 81 | Adds hands-on reporting on headsets, spatial computing and input devices. |
| [Samsung Global Newsroom](https://news.samsung.com/global/feed) | 131 | Tracks manufacturer announcements on displays, chips, appliances and connected devices. |
| [Semiconductor Engineering](https://semiengineering.com/feed/) | 6 | Covers manufacturing bottlenecks, packaging and the economics of future chips. |
| [ServeTheHome](https://www.servethehome.com/feed/) | 33 | Provides equipment reviews that help test claims about servers and networking gear. |
| [TechCrunch · Hardware](https://techcrunch.com/category/hardware/feed/) | Core | Reports on hardware startups, manufacturing and new devices. |
| [TechSpot](https://www.techspot.com/backend.xml) | 159 | Provides reporting on processor launches, graphics hardware and consumer computing trends. |
| [Tom's Hardware](https://www.tomshardware.com/feeds.xml) | Core | Tracks computing hardware, processors and component launches. |
| [US Consumer Product Safety Commission Recalls](https://www.cpsc.gov/Newsroom/CPSC-RSS-Feed/Recalls-RSS) | 113 | Flags official consumer recalls, including electronic devices, batteries and chargers. |

## Identity & privacy

| Publisher | Directory | Coverage |
| --- | --- | --- |
| [404 Media](https://www.404media.co/rss/) | 4 | Investigates data brokers, platform abuse and overlooked privacy risks. |
| [Access Now](https://www.accessnow.org/feed/) | 31 | Tracks connectivity restrictions, digital rights and civil society concerns worldwide. |
| [Biometric Update](https://www.biometricupdate.com/feed) | 10 | Tracks identity systems, wearable sensors, biometric privacy and procurement. |
| [CNIL France](https://www.cnil.fr/fr/rss) | 101 | Follows French privacy enforcement, certification and data protection guidance in French. |
| [Digital Rights Foundation](https://www.digitalrightsfoundation.pk/feed/) | 104 | Adds reports on online safety and digital rights in Pakistan in English and Urdu. |
| [EFF](https://www.eff.org/rss/updates.xml) | Core | Tracks civil liberties, privacy and digital rights across technology policy. |
| [Electronic Privacy Information Center](https://epic.org/feed/) | 12 | Flags privacy litigation and regulatory challenges to new data practices. |
| [European Digital Rights](https://edri.org/feed/) | 20 | Adds civil society analysis of European surveillance and digital legislation. |
| [FIDO Alliance](https://fidoalliance.org/feed/) | 11 | Provides primary announcements about passkeys and authentication standards. |
| [Mozilla Blog](https://blog.mozilla.org/en/feed/) | 144 | Brings direct announcements about browser privacy, open technology and digital policy. |
| [noyb](https://noyb.eu/en/rss.xml) | 26 | Tracks European privacy complaints and enforcement through a claimant’s perspective. |
| [Office of the Privacy Commissioner of Canada](https://www.priv.gc.ca/en/rss/news/) | 102 | Reports Canadian privacy investigations, compliance findings and public guidance. |
| [Open Rights Group](https://www.openrightsgroup.org/feed/) | 146 | Follows UK surveillance policy, online rights and data protection from a civil liberties perspective. |
| [OpenID Foundation](https://openid.net/feed/) | 37 | Tracks interoperability and governance of digital identity systems. |
| [Privacy Guides News](https://www.privacyguides.org/news/rss/) | 103 | Covers consumer privacy, biometric surveillance and digital rights developments. |
| [Privacy International](https://www.privacyinternational.org/rss.xml) | 46 | Examines the effects of data collection and surveillance across jurisdictions. |
| [Proton Blog](https://proton.me/blog/feed) | 91 | Tracks consumer privacy products and a provider’s view of data protection policy. |
| [Tor Project Blog](https://blog.torproject.org/rss.xml) | 181 | Provides first-party privacy software release news. |

## Policy & trust

| Publisher | Directory | Coverage |
| --- | --- | --- |
| [ARTICLE 19](https://www.article19.org/feed/) | 105 | Tracks free expression, network restrictions and technology governance across regions. |
| [Center for Data Innovation](https://datainnovation.org/feed/) | 88 | Tracks AI governance, data policy and emerging technology through ITIF’s specialist research center. |
| [European Commission Press Corner](https://ec.europa.eu/commission/presscorner/api/rss) | 17 | Surfaces official EU competition, technology and regulatory decisions. |
| [European Data Protection Board](https://www.edpb.europa.eu/feed/news_en) | Core | Provides European privacy decisions and guidance directly from regulators. |
| [FedScoop](https://fedscoop.com/feed/) | 94 | Tracks federal IT acquisition, digital services and agency modernization. |
| [Freedom House](https://freedomhouse.org/rss.xml) | 78 | Adds reporting on Internet freedom, censorship and civil liberties. |
| [Full Fact](https://fullfact.org/feed/) | 89 | Highlights contested claims and methods for checking public information. |
| [Google Search Central Blog](https://developers.google.com/search/blog/feed.xml) | 50 | Provides first-party indexing and search changes to check against SEO commentary. |
| [Internet Governance Project](https://www.internetgovernance.org/feed/) | 149 | Adds academic analysis of internet institutions, identity policy and technology trade. |
| [Internet Policy Review](https://policyreview.info/feed) | 68 | Adds academic perspectives on platform governance, digital rights and trust. |
| [Internet Society](https://www.internetsociety.org/feed/) | 64 | Tracks Internet access, resilience and governance across national boundaries. |
| [Nieman Journalism Lab](https://www.niemanlab.org/feed/) | 95 | Covers changes to news distribution, search referrals and audience trust. |
| [Open Source Initiative](https://opensource.org/feed/) | 108 | Covers software licensing, open standards and policy decisions affecting developers. |
| [Oxford Internet Institute](https://www.oii.ox.ac.uk/feed/) | 147 | Adds research on AI governance, digital infrastructure and the public impact of platforms. |
| [Pew Research Center](https://www.pewresearch.org/feed/) | 175 | Provides survey evidence on digital adoption, news habits and public attitudes. |
| [ProPublica](https://www.propublica.org/feeds/propublica/main) | 60 | Adds investigative reporting on institutions, public spending and accountability. |
| [Search Engine Journal](https://www.searchenginejournal.com/feed/) | 34 | Tracks search visibility, AI answers and changes to publisher discovery. |
| [Social Media Today](https://www.socialmediatoday.com/feeds/news/) | 72 | Flags platform policy and distribution changes affecting public account visibility. |
| [StateScoop](https://statescoop.com/feed/) | 97 | Adds state and local government technology contracts and public service changes. |
| [Techdirt](https://www.techdirt.com/feed/) | 84 | Adds a civil liberties perspective on platform rules, copyright and speech. |
| [UK Department for Science, Innovation and Technology](https://www.gov.uk/government/organisations/department-for-science-innovation-and-technology.atom) | 42 | Tracks UK research investments, digital policy and public technology programs. |
| [UK Government Digital Service](https://gds.blog.gov.uk/feed/) | 106 | Explains changes to UK digital public services and identity verification. |
| [United Nations Foundation](https://unfoundation.org/feed/) | 107 | Connects international cooperation, health priorities and emerging technology governance. |

## Public health

| Publisher | Directory | Coverage |
| --- | --- | --- |
| [Direct Relief](https://www.directrelief.org/feed/) | 120 | Covers emergency health support, medical supply logistics and disaster response. |
| [Fierce Healthcare](https://www.fiercehealthcare.com/rss/xml) | 123 | Follows healthcare delivery, digital systems and changes in provider policy. |
| [Healthcare Dive](https://www.healthcaredive.com/feeds/news/) | 83 | Tracks service disruptions, provider consolidation and operational pressures. |
| [KFF Health News](https://kffhealthnews.org/feed/) | 13 | Investigates health systems, access and the impact of policy decisions. |
| [Médecins Sans Frontières](https://www.msf.org/rss/all) | 121 | Provides field reports on health emergencies, access to care and humanitarian response. |
| [New Scientist Health](https://www.newscientist.com/subject/health/feed/) | 122 | Reports on health research, clinical innovation and evidence behind medical headlines. |
| [NHS England News](https://www.england.nhs.uk/feed/) | 119 | Supplies official updates on healthcare capacity, public campaigns and digital services. |
| [Our World in Data](https://ourworldindata.org/atom.xml) | 65 | Offers longer-term context for claims about health outcomes and societal change. |
| [The BMJ](https://www.bmj.com/rss/recent.xml) | 178 | Provides editorial coverage of healthcare policy and health system pressures. |
| [The Conversation US Health](https://theconversation.com/us/health/articles.atom) | 74 | Offers academic explanations of emerging health issues and policy trade-offs. |
| [UN News Health](https://news.un.org/feed/subscribe/en/news/topic/health/feed/rss.xml) | 54 | Places regional health developments in the context of global response efforts. |
| [US FDA Recalls](https://www.fda.gov/about-fda/contact-fda/stay-informed/rss-feeds/recalls/rss.xml) | 172 | Provides official consumer alerts and recall notices for regulated products. |

## Software & cloud

| Publisher | Directory | Coverage |
| --- | --- | --- |
| [AWS News Blog](https://aws.amazon.com/blogs/aws/feed/) | 67 | Flags new cloud services and infrastructure availability from the provider. |
| [CIO Dive](https://www.ciodive.com/feeds/news/) | 143 | Shows how enterprise technology buyers respond to AI adoption, legacy systems and costs. |
| [Cloud Native Computing Foundation](https://www.cncf.io/feed/) | 45 | Surfaces infrastructure project milestones and cloud ecosystem adoption. |
| [GitHub Blog](https://github.blog/feed/) | 21 | Tracks changes affecting developers, software supply chains and AI tools. |
| [Go Blog](https://go.dev/blog/feed.atom) | 179 | Follows changes in the Go language and developer tools from the project team. |
| [InfoQ](https://www.infoq.com/feed/) | 80 | Tracks software architecture changes and lessons from production engineering teams. |
| [Internet Engineering Task Force Blog](https://www.ietf.org/blog/feed/) | 35 | Explains decisions shaping the next generation of Internet standards. |
| [Kubernetes Blog](https://kubernetes.io/feed.xml) | 56 | Flags changes in the software used to operate containerized services. |
| [Linux Foundation Press Releases](https://www.linuxfoundation.org/press/rss.xml) | 135 | Covers open-source project launches, shared infrastructure and industry collaborations. |
| [Linux.com](https://www.linux.com/feed/) | 184 | Covers open infrastructure, Linux ecosystems and community announcements. |
| [LWN.net](https://lwn.net/headlines/rss) | 90 | Follows Linux development and the governance of critical open-source software. |
| [Microsoft Azure Blog](https://azure.microsoft.com/en-us/blog/feed/) | 85 | Adds first-party cloud infrastructure announcements from a second major provider. |
| [PostgreSQL News](https://www.postgresql.org/news.rss) | 138 | Follows database releases, extensions and community announcements. |
| [Python Insider](https://blog.python.org/feeds/posts/default) | 137 | Tracks Python releases, supported versions and changes to the language ecosystem. |
| [Red Hat Blog](https://www.redhat.com/en/rss/blog) | 153 | Adds first-party updates on enterprise Linux, hybrid cloud and infrastructure adoption. |
| [Rust Blog](https://blog.rust-lang.org/feed.xml) | 136 | Provides official Rust language, package ecosystem and release updates. |
| [The Document Foundation Blog](https://blog.documentfoundation.org/feed/) | 139 | Follows LibreOffice releases, open document standards and software governance. |
| [The New Stack](https://thenewstack.io/feed/) | 69 | Tracks how engineering teams adopt cloud platforms, observability and developer tooling. |
| [W3C Blog](https://www.w3.org/blog/feed/) | 59 | Tracks open web standards and accessibility developments affecting digital services. |
| [WordPress News](https://wordpress.org/news/feed/) | 180 | Reports publishing platform releases and project updates. |
