namespace SignalWatch;

public static partial class Intelligence
{
    public static IReadOnlyList<Topic> Catalog { get; } = BuildCatalog();

    private static IReadOnlyList<Topic> BuildCatalog()
    {
        var topics = new List<Topic>();
        void Add(string group, string name, string aliases)
        {
            // The display name itself is always a searchable phrase.
            topics.Add(new(name, group, [name, .. aliases.Split('|', StringSplitOptions.TrimEntries)]));
        }

        const string cyber = "Cybersecurity";
        Add(cyber, "Information security", "infosec|info sec|cybersec|cybersecurity|cyber security|cyberattack|cyberattacks|cyber attack|cyber attacks|cyber incident");
        Add(cyber, "Ransomware", "ransom demand|ransom payment|ransom gang|cyber extortion|double extortion");
        Add(cyber, "Data breaches", "breach|breached|data leak|leaked data|data exposure|data theft|stolen data|exposed records");
        Add(cyber, "Phishing", "smishing|vishing|spearphishing|social engineering|impersonation scam|business email compromise");
        Add(cyber, "Malware", "malicious software|spyware|infostealer|infostealers|botnet|botnets|trojan|stalkerware");
        Add(cyber, "Security updates", "security update|security patch|security patches|emergency patch|emergency patches|security fix|patch tuesday|security advisory|security bulletin");
        Add(cyber, "Vulnerability management", "vulnerability|vulnerabilities|zero day|0 day|cve|security flaw|security flaws|vulnerability disclosure");
        Add(cyber, "Incident response", "incident management|breach response|digital forensics|emergency directive|cyber emergency");
        Add(cyber, "Threat intelligence", "threat report|threat landscape|threat actors|threat actor|threat detection|threat hunting");
        Add(cyber, "Network security", "firewall|firewalls|network protection|ddos|denial of service|zero trust|secure networking");
        Add(cyber, "Endpoint protection", "endpoint security|edr|xdr|antivirus|mobile security|device security|endpoint detection");
        Add(cyber, "Security operations", "security operations center|siem|managed detection|security monitoring|cyber resilience|security teams");

        const string privacy = "Identity & privacy";
        Add(privacy, "Digital identity", "digital id|identity verification|identity management|identity proofing|identity provider|iam|identity security");
        Add(privacy, "Authentication", "passkeys|passkey|passwords|passwordless|multi factor|multifactor|two factor|mfa|2fa|fido2");
        Add(privacy, "Access control", "access management|least privilege|privileged access|authorization|single sign on|oauth|openid");
        Add(privacy, "Identity theft", "identity fraud|synthetic identity|account takeover|stolen identity|stolen credentials");
        Add(privacy, "Data privacy", "privacy|personal data|personal information|data protection|data minimization|consent management");
        Add(privacy, "Biometrics", "biometric|facial recognition|face recognition|voice recognition|fingerprint scanner|face scan");
        Add(privacy, "Surveillance", "mass monitoring|location tracking|tracking technology|location data|phone tracking");
        Add(privacy, "Data brokers", "data broker|people search|ad tracking|targeted advertising|advertising id|third party cookies");
        Add(privacy, "Secure messaging", "end to end encryption|encrypted messaging|encrypted chats|message privacy|encrypted communications");
        Add(privacy, "Encryption", "cryptography|encrypted data|key management|digital certificates|public key infrastructure|certificate authority|tls");
        Add(privacy, "Privacy engineering", "differential privacy|anonymization|anonymisation|privacy preserving|privacy enhancing|confidential computing");
        Add(privacy, "Child safety online", "age verification|age assurance|children online|children's privacy|child online safety|online safety for children");

        const string ai = "AI & autonomy";
        Add(ai, "Artificial intelligence", "ai|machine learning|neural networks|deep learning|artificial general intelligence");
        Add(ai, "Generative AI", "genai|language model|language models|llm|llms|foundation model|foundation models|chatbot|chatbots|chatgpt|image generation");
        Add(ai, "AI agents", "ai agent|agentic|autonomous agents|agent frameworks|model context protocol|coding agents|coding assistant");
        Add(ai, "AI safety", "ai risk|ai risks|model safety|ai alignment|ai safeguards|ai security|responsible ai|ai assurance|ai misuse");
        Add(ai, "Model evaluation", "ai evaluations|model evaluations|ai benchmark|ai benchmarks|model reliability|model testing|hallucinations|model accuracy");
        Add(ai, "AI governance", "ai act|ai ethics|ai regulation|ai regulations|ai policy|algorithmic accountability|ai standards|ai oversight");
        Add(ai, "AI infrastructure", "ai chips|ai chip|ai hardware|ai accelerators|gpu|gpus|inference costs|training compute|ai data centers");
        Add(ai, "Synthetic media", "deepfake|deepfakes|fake video|ai generated images|voice cloning|synthetic voices|ai generated content");
        Add(ai, "Computer vision", "object detection|machine vision|visual recognition|image recognition|image classification");
        Add(ai, "Robotics", "robot|robots|humanoid|humanoids|robotic systems|industrial automation|embodied ai");
        Add(ai, "Autonomous vehicles", "self driving|driverless|robotaxi|robotaxis|automated driving|autonomous driving|autonomous vehicle");
        Add(ai, "Edge AI", "on device ai|local ai|edge inference|tinyml|small language models|embedded ai");

        const string tech = "Emerging tech";
        Add(tech, "Quantum computing", "quantum computer|quantum computers|quantum processor|quantum technology|qubit|qubits|quantum networks");
        Add(tech, "Post-quantum security", "post quantum|quantum safe|quantum resistant|pqc|quantum readiness");
        Add(tech, "Semiconductors", "semiconductor|chips|chipmaker|chipmakers|chip fabrication|microchips|chip manufacturing|chip production");
        Add(tech, "Advanced computing", "supercomputer|supercomputing|high performance computing|exascale|neuromorphic|computing architecture");
        Add(tech, "Photonics", "photonic|optical computing|optical interconnect|optical communication|silicon photonics|optoelectronics");
        Add(tech, "Next-generation networks", "5g|6g|wi fi 7|wi fi 8|wireless networks|mobile networks|wireless technology");
        Add(tech, "Space technology", "satellite|satellites|spaceflight|space industry|space station|space weather|orbital debris");
        Add(tech, "Extended reality", "virtual reality|augmented reality|mixed reality|smart glasses|headsets|spatial computing");
        Add(tech, "Advanced materials", "nanotechnology|nanomaterials|graphene|superconductor|superconductors|materials science|metamaterials");
        Add(tech, "Advanced manufacturing", "3d printing|additive manufacturing|smart factories|industrial robotics|digital twins");
        Add(tech, "Neurotechnology", "brain computer interface|brain implant|brain implants|neural interface|neural implants|neurotech");
        Add(tech, "Decentralized systems", "blockchain|distributed ledger|decentralized networks|web3|decentralised systems|decentralized identity");

        const string software = "Software & cloud";
        Add(software, "Cloud security", "cloud protection|cloud risk|cloud breach|cloud misconfiguration|cloud identity|cloud native security");
        Add(software, "Cloud computing", "cloud services|cloud infrastructure|cloud storage|public cloud|hybrid cloud|cloud providers|aws|azure|google cloud");
        Add(software, "Software supply chain", "software supply chains|package registry|sbom|software bill of materials|software dependencies|dependency management|package repositories");
        Add(software, "Open source", "open source software|open source projects|linux|github|gitlab|open standards|open software");
        Add(software, "Application security", "appsec|web security|web application security|api security|software security|browser security");
        Add(software, "Secure development", "secure by design|secure by default|devsecops|memory safety|secure coding|secure software|code signing");
        Add(software, "Container security", "containerization|kubernetes|docker|container registry|container images|cloud native applications");
        Add(software, "Data security", "data loss prevention|database security|data access|data governance|sensitive data|data safeguards");
        Add(software, "Service reliability", "service outage|outage|outages|downtime|service disruption|site reliability|service interruption");
        Add(software, "Disaster recovery", "backup|backups|business continuity|data recovery|recovery plan|operational resilience");
        Add(software, "Edge computing", "edge devices|edge networks|edge infrastructure|fog computing|distributed computing");
        Add(software, "Hardware security", "secure boot|trusted platform module|secure enclave|firmware|device integrity|hardware root of trust");

        const string infra = "Critical infrastructure";
        Add(infra, "Infrastructure security", "critical infrastructure|infrastructure protection|essential services|critical systems|infrastructure resilience");
        Add(infra, "Industrial security", "operational technology|industrial control|ot security|industrial cybersecurity|scada|industrial systems");
        Add(infra, "Connected devices", "internet of things|iot|smart devices|smart home|connected device|connected cars|wearables");
        Add(infra, "Energy security", "power grid|electric grid|electricity grid|power outage|power outages|blackout|blackouts|energy infrastructure");
        Add(infra, "Clean energy", "solar energy|wind power|solar power|renewable energy|clean power|renewables|energy transition|geothermal");
        Add(infra, "Energy storage", "battery|batteries|grid storage|battery storage|solid state batteries|energy density");
        Add(infra, "Water security", "drinking water|water infrastructure|water supply|water systems|water treatment|water utilities");
        Add(infra, "Telecommunications", "telecom|telecoms|internet outage|undersea cables|subsea cables|broadband|internet infrastructure");
        Add(infra, "Transport security", "transportation security|rail safety|aviation safety|air traffic|airport security|rail infrastructure|transport disruption");
        Add(infra, "Maritime security", "shipping routes|port security|shipping disruption|maritime safety|port operations|shipping industry");
        Add(infra, "Data centers", "data center|data centre|data centres|datacenter|datacenters|hyperscale|server farms");
        Add(infra, "Climate resilience", "climate risk|climate adaptation|extreme weather|wildfire|wildfires|heat waves|flood risk|disaster preparedness");

        const string bio = "Biosecurity";
        Add(bio, "Biosecurity policy", "biosec|bio sec|biosecurity|bio security|biological security|biological risks|biological risk|biological threats|biorisk");
        Add(bio, "Biosafety", "laboratory safety|biosafety standards|lab safety|safety oversight|laboratory accreditation");
        Add(bio, "Research governance", "research oversight|research integrity|responsible research|research ethics|research security|bioethics|dual use research");
        Add(bio, "Biotechnology", "biotech|life sciences|bioeconomy|biomanufacturing|biotechnology regulation|biomedical research");
        Add(bio, "Genomic privacy", "genetic privacy|genetic data|genomic data|dna privacy|dna data|health data privacy|biobank|biobanks");
        Add(bio, "Health security", "global health security|health emergency|pandemic preparedness|pandemic prevention|pandemic response|health preparedness");
        Add(bio, "One Health", "zoonotic diseases|zoonotic disease|animal and human health|zoonoses|environmental health|zoonotic");
        Add(bio, "Animal health", "animal disease|animal welfare|veterinary health|livestock health|avian influenza|bird flu|wildlife health");
        Add(bio, "Plant health", "crop disease|plant disease|plant protection|crop protection|plant pests|agricultural biosecurity");
        Add(bio, "Food safety", "food recall|food recalls|foodborne|food contamination|food standards|contaminated food");
        Add(bio, "Ecosystem security", "biodiversity|invasive species|habitat loss|species conservation|ecological risk|environmental protection");
        Add(bio, "Health infrastructure", "hospital security|hospital systems|healthcare cybersecurity|health system resilience|healthcare infrastructure|hospital networks");

        const string health = "Public health";
        Add(health, "Public health policy", "public health|health policy|health regulation|health authorities|health officials|world health organization");
        Add(health, "Outbreaks", "outbreak|epidemic|epidemics|pandemic|disease spread|cases surge|disease cluster");
        Add(health, "Disease surveillance", "health surveillance|disease monitoring|wastewater monitoring|early warning systems|epidemiology|outbreak detection");
        Add(health, "Immunization", "immunisation|vaccination|vaccinations|vaccine|vaccines|vaccinated|vaccine access");
        Add(health, "Antimicrobial resistance", "antibiotic resistance|antibiotic resistant|drug resistant|amr|antimicrobial stewardship");
        Add(health, "Infectious diseases", "infectious disease|covid|influenza|measles|dengue|malaria|tuberculosis|mpox|polio|respiratory infections");
        Add(health, "Medical devices", "medical device|device recall|device recalls|medical technology|medtech|health devices");
        Add(health, "Digital health", "health tech|healthtech|electronic health records|patient data|telemedicine|telehealth|ai in healthcare");
        Add(health, "Drug safety", "drug recall|drug recalls|drug approval|drug approvals|patient safety|medicine safety|pharmacovigilance");
        Add(health, "Health supply chains", "drug shortage|drug shortages|medicine shortages|medical supplies|essential medicines|pharmaceutical supply");
        Add(health, "Air quality", "air pollution|wildfire smoke|indoor air|particulate pollution|smog|air quality alert");
        Add(health, "Emergency preparedness", "emergency response|emergency management|humanitarian crisis|emergency planning|state of emergency|emergency services");

        const string economic = "Economic security";
        Add(economic, "Contracts & procurement", "procurement|contract award|contract awards|contract awarded|awarded a contract|awarded the contract|wins contract|wins a contract|wins the contract|contracts won|government contract|government contracts|public contract|public contracts|defence contract|defence contracts|defense contract|defense contracts|supply agreement|contract worth|public tender|public tenders|competitive tender|framework agreement|contracting authority");
        Add(economic, "Supply chain resilience", "supply chain|supply chains|supply shortage|supply disruption|supply constraints|supply shock");
        Add(economic, "Economic security", "economic resilience|economic risk|strategic industries|industrial policy|economic disruption|supply security");
        Add(economic, "Trade policy", "tariff|tariffs|trade restrictions|trade agreement|trade tensions|trade war|export controls|export restrictions");
        Add(economic, "Critical minerals", "rare earth|rare earths|critical materials|lithium|cobalt|critical resources|strategic minerals");
        Add(economic, "Food security", "food insecurity|food shortages|food supply|crop losses|food prices|agricultural resilience|food crisis");
        Add(economic, "Financial stability", "bank failure|bank failures|systemic risk|banking crisis|financial crisis|liquidity crisis|financial resilience");
        Add(economic, "Payment security", "payment fraud|payment systems|digital payments|card fraud|banking security|payment processing|payment cards");
        Add(economic, "Financial crime", "fraud|scam|scams|money laundering|financial fraud|fraud prevention|investment scam");
        Add(economic, "Digital assets", "cryptocurrency|cryptocurrencies|crypto|bitcoin|ethereum|stablecoin|stablecoins|digital currency|defi");
        Add(economic, "Cyber insurance", "cyber liability|cyber coverage|insurance claims|insurance risk|cyber risk insurance");
        Add(economic, "Technology investment", "venture capital|funding round|seed funding|series a funding|startup funding|tech investment|technology funding");
        Add(economic, "Workforce resilience", "skills gap|staff shortages|labor shortage|labour shortage|cyber workforce|skills shortage|workforce development|layoffs");

        const string policy = "Policy & trust";
        Add(policy, "Cyber policy", "cybersecurity regulation|cybersecurity laws|cybersecurity strategy|cyber policy|cybersecurity policy|nis2|cyber resilience act");
        Add(policy, "Digital regulation", "digital markets act|digital services act|tech regulation|technology policy|online safety act|digital rights|digital policy");
        Add(policy, "Privacy regulation", "gdpr|ccpa|privacy law|privacy laws|data protection law|privacy rules|privacy act");
        Add(policy, "Risk management", "risk assessment|risk assessments|governance risk|risk mitigation|enterprise risk|risk framework|third party risk");
        Add(policy, "Standards & compliance", "compliance|security standards|international standards|security framework|security certification|regulatory requirements");
        Add(policy, "Information integrity", "misinformation|disinformation|fake news|information manipulation|influence campaign|false claims|fact checking");
        Add(policy, "Content authenticity", "content provenance|content credentials|watermarking|media authenticity|c2pa|digital provenance|digital watermark");
        Add(policy, "Election security", "voting systems|election interference|election integrity|election misinformation|electoral security|voting machines");
        Add(policy, "Platform safety", "content moderation|online harms|online safety|trust and safety|social media safety|platform governance");
        Add(policy, "Competition policy", "antitrust|anti competitive|competition law|monopoly|market dominance|competition watchdog");
        Add(policy, "Intellectual property", "copyright|patent|patents|trade secrets|copyrights|licensing dispute|copyright law");
        Add(policy, "Digital sovereignty", "data sovereignty|data localization|data localisation|sovereign cloud|technology sovereignty|data residency|internet governance");

        const string hardware = "Hardware";
        Add(hardware, "Privacy wearables", "privacy wearable|privacy mask|privacy masks|facial recognition mask|face recognition mask|privacy glasses|privacy visor|privacy eyewear|mask that blocks ai facial recognition|wearable privacy|privacy clothing|biometric privacy wearables");
        Add(hardware, "Wearable devices", "wearables|wearable device|smartwatch|smartwatches|smart watch|smart ring|smart rings|fitness tracker|smart clothing|wearable sensors");
        Add(hardware, "Biometric devices", "fingerprint scanner|fingerprint scanners|fingerprint sensor|fingerprint sensors|iris scanner|iris scanners|facial recognition camera|facial recognition cameras|biometric scanner|biometric scanners|biometric sensor|biometric sensors|biometric reader|biometric readers|face scanner");
        Add(hardware, "Imaging & sensors", "sensor|sensors|image sensor|depth camera|digital camera|camera module|smart cameras|computer vision hardware|optical sensors|smart doorbell|video doorbell");
        Add(hardware, "Personal electronics", "smartphone|smartphones|laptop|laptops|tablet computer|mobile devices|foldable phone|iphone|mobile phone|earbuds|headphones");
        Add(hardware, "Spatial displays", "smart glasses|ar glasses|vr headset|vr headsets|mixed reality headset|head mounted display|augmented reality glasses|oled display|microled");
        Add(hardware, "Processors & chips", "processor|processors|cpu|cpus|gpu|gpus|microprocessor|chipset|ai chips|ai chip|accelerator chip|graphics card|graphics cards|system on chip|semiconductor|semiconductors");
        Add(hardware, "Memory & storage", "ssd|ssds|nvme|flash storage|flash memory|hard drive|hard drives|memory chip|dram|ddr5|high bandwidth memory|hbm|nand flash");
        Add(hardware, "Device integrity", "hardware security|secure boot|firmware|device security|secure element|secure enclave|trusted platform module|security chip|hardware security module|hardware security keys|yubikey");
        Add(hardware, "Networking equipment", "router|routers|modem|modems|ethernet switch|network switch|network adapter|wireless access point|wifi hardware|wireless router|mesh wifi");
        Add(hardware, "Embedded electronics", "embedded systems|embedded devices|microcontrollers|microcontroller|single board computer|raspberry pi|arduino|iot device|iot devices|development board|embedded hardware");
        Add(hardware, "Server hardware", "server racks|server rack|gpu servers|server hardware|rack servers|data center hardware|liquid cooling|immersion cooling|server cooling");
        Add(hardware, "Battery technology", "battery cells|battery pack|solid state batteries|solid state battery|lithium ion battery|lithium ion batteries|sodium ion battery|battery technology|rechargeable batteries");
        Add(hardware, "Electronics manufacturing", "chip fabrication|chip manufacturing|semiconductor manufacturing|chip factories|chip factory|advanced packaging|silicon wafer|chip foundry|circuit board|circuit boards|chiplets|electronics manufacturing");
        Add(hardware, "Health devices", "medical device|medical devices|hearing aid|hearing aids|health tracker|glucose monitor|wearable health|health wearables|medical sensors|digital health devices");
        return topics.AsReadOnly();
    }
}
