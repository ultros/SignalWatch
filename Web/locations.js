(() => {
    'use strict';

    // Approximate map label positions adapted from Natural Earth Admin 0, 1:50m
    // https://www.naturalearthdata.com/downloads/50m-cultural-vectors/50m-admin-0-countries/
    // [country or region, latitude, longitude, optional aliases]
    const places = [
        ["Afghanistan",34.2,66.5,"Afghan|Kabul"],
        ["Albania",40.7,20.1],
        ["Algeria",27.4,2.8,"Algerian|Algiers"],
        ["Andorra",42.5,1.5],
        ["Angola",-12.2,18],
        ["Antigua and Barbuda",17.4,-61.8],
        ["Argentina",-33.5,-64.2,"Argentinian|Argentine|Buenos Aires"],
        ["Armenia",40.5,44.8,"Armenian|Yerevan"],
        ["Australia",-24.1,134,"Australian|Canberra|New South Wales"],
        ["Austria",47.5,14.1,"Austrian|Vienna"],
        ["Azerbaijan",40.4,47.2,"Azerbaijani|Baku"],
        ["Bahamas",24.5,-77.5],
        ["Bahrain",26.1,50.6,"Bahraini"],
        ["Bangladesh",24.2,89.7,"Bangladeshi|Dhaka"],
        ["Barbados",13.2,-59.6],
        ["Belarus",53.8,28.4,"Belarusian|Minsk"],
        ["Belgium",50.8,4.8,"Belgian|Brussels"],
        ["Belize",17.2,-88.7],
        ["Benin",10.3,2.4],
        ["Bhutan",27.5,90],
        ["Bolivia",-16.7,-64.6],
        ["Bosnia and Herzegovina",44.1,18.1,"Bosnia|Bosnian"],
        ["Botswana",-22.1,24.2],
        ["Brazil",-10.8,-53.3,"Brazilian|Brasília|Brasilia|São Paulo|Sao Paulo|Rio de Janeiro"],
        ["Brunei",4.4,114.6],
        ["Bulgaria",42.5,25.2,"Bulgarian"],
        ["Burkina Faso",12.7,-1.4],
        ["Burundi",-3.3,29.9],
        ["Cambodia",12.6,104.5,"Cambodian|Phnom Penh"],
        ["Cameroon",4.6,12.5,"Cameroonian"],
        ["Canada",60.3,-101.9,"Canadian|Ottawa|Toronto|Montreal|Montréal"],
        ["Cape Verde",15.1,-23.6,"Cabo Verde"],
        ["Central African Republic",7,20.9],
        ["Chad",15.1,18.6,"Chadian|Republic of Chad|N'Djamena"],
        ["Chile",-38.2,-72.3,"Chilean"],
        ["China",35.3,104,"PRC|P.R.C|Chinese|Beijing|Shanghai|Shenzhen|Guangzhou|Wuhan"],
        ["Colombia",3.4,-73.2,"Colombian|Bogotá|Bogota"],
        ["Comoros",-11.7,43.3],
        ["Costa Rica",10.1,-84.1],
        ["Croatia",45.8,16.4,"Croatian|Zagreb"],
        ["Cuba",21.3,-78,"Cuban|Havana"],
        ["Cyprus",34.9,33.1],
        ["Czech Republic",49.9,15.4,"Czechia|Czech|Prague"],
        ["Democratic Republic of the Congo",-1.9,23.5,"DRC|DR Congo|Democratic Republic of Congo|Congo-Kinshasa|Kinshasa"],
        ["Denmark",56,9,"Danish|Copenhagen"],
        ["Djibouti",12,42.5],
        ["Dominica",15.5,-61.3],
        ["Dominican Republic",19.1,-70.7],
        ["East Timor",-8.8,125.9,"Timor-Leste"],
        ["Ecuador",-1.3,-78.2],
        ["Egypt",26.2,29.4,"Egyptian|Cairo"],
        ["El Salvador",13.7,-88.9],
        ["Equatorial Guinea",2.3,9],
        ["Eritrea",15.8,38.3],
        ["Estonia",58.7,25.9,"Estonian|Tallinn"],
        ["Eswatini",-26.5,31.5,"Swaziland"],
        ["Ethiopia",8,39.1,"Ethiopian|Addis Ababa"],
        ["Federated States of Micronesia",6.9,158.2],
        ["Fiji",-17.8,178],
        ["Finland",63.3,27.3,"Finnish|Helsinki"],
        ["France",46.7,2.6,"Paris"],
        ["Gabon",-0.4,11.8],
        ["Gambia",13.5,-15.4],
        ["Georgia",41.9,43.7,"Republic of Georgia|Tbilisi"],
        ["Germany",51,9.7,"German|Berlin|Munich|Frankfurt|Hamburg|Deutschland"],
        ["Ghana",7.7,-1,"Ghanaian|Accra"],
        ["Greece",39.5,21.7,"Athens"],
        ["Greenland",74.3,-39.3],
        ["Grenada",12.1,-61.7],
        ["Guatemala",15,-90.5],
        ["Guinea",10.6,-10],
        ["Guinea-Bissau",12.2,-14.5,"Guinea Bissau"],
        ["Guyana",5.1,-58.9],
        ["Haiti",19.3,-72.2],
        ["Honduras",14.8,-86.9],
        ["Hong Kong",22.4,114.1],
        ["Hungary",47.1,19.4,"Hungarian|Budapest"],
        ["Iceland",64.8,-18.7],
        ["India",22.7,79.4,"Indian|New Delhi|Mumbai|Bengaluru|Bangalore"],
        ["Indonesia",-1,101.9,"Indonesian|Jakarta"],
        ["Iran",32.2,54.9,"Iranian|Tehran"],
        ["Iraq",33.1,43.3,"Iraqi|Baghdad"],
        ["Ireland",53.1,-7.8,"Irish|Dublin"],
        ["Israel",31.4,34.9,"Israeli|Tel Aviv"],
        ["Italy",44.7,11.1,"Italian|Rome"],
        ["Ivory Coast",7.5,-5.6,"Côte d'Ivoire|Cote d'Ivoire"],
        ["Jamaica",18.1,-77.3],
        ["Japan",36.1,138.4,"Japanese|Tokyo|Osaka"],
        ["Jordan",30.8,36.4,"Jordanian|Amman|Kingdom of Jordan"],
        ["Kazakhstan",49.1,68.7,"Kazakh|Kazakhstani|Astana"],
        ["Kenya",0.5,37.9,"Kenyan|Nairobi"],
        ["Kiribati",1.8,-157.4],
        ["Kosovo",42.6,20.9],
        ["Kuwait",29.4,47.3,"Kuwaiti"],
        ["Kyrgyzstan",41.7,74.5],
        ["Laos",19.4,102.5],
        ["Latvia",57.1,25.5,"Latvian|Riga"],
        ["Lebanon",34.1,36,"Lebanese|Beirut"],
        ["Lesotho",-29.5,28.2],
        ["Liberia",6.4,-9.5],
        ["Libya",26.6,18,"Libyan"],
        ["Liechtenstein",47.1,9.6],
        ["Lithuania",55.1,24.1,"Lithuanian|Vilnius"],
        ["Luxembourg",49.7,6.1],
        ["Macau",22.1,113.6,"Macao"],
        ["Madagascar",-18.6,46.7],
        ["Malawi",-13.4,33.6],
        ["Malaysia",2.5,113.8,"Malaysian|Kuala Lumpur"],
        ["Maldives",4.2,73.5],
        ["Mali",18.7,-2],
        ["Malta",35.9,14.4],
        ["Marshall Islands",7.1,171.2],
        ["Mauritania",19.6,-9.7],
        ["Mauritius",-20.3,57.6],
        ["Mexico",23.9,-102.3,"Mexican|México"],
        ["Moldova",47.4,28.5,"Moldovan"],
        ["Monaco",43.7,7.4],
        ["Mongolia",46,104.2],
        ["Montenegro",42.8,19.1],
        ["Morocco",31.7,-7.2,"Moroccan|Rabat"],
        ["Mozambique",-13.9,37.8],
        ["Myanmar",21.6,95.8,"Burma|Burmese|Yangon"],
        ["Namibia",-20.6,17.1],
        ["Nauru",-0.5,166.9],
        ["Nepal",28.3,83.6,"Nepalese|Nepali|Kathmandu"],
        ["Netherlands",52.4,5.6,"Dutch|Amsterdam|The Hague"],
        ["New Zealand",-41,174,"NZ|Auckland"],
        ["Nicaragua",12.7,-85.1],
        ["Niger",17.4,9.5],
        ["Nigeria",9.4,7.5,"Nigerian|Lagos|Abuja"],
        ["North Korea",39.9,126.4,"North Korean|DPRK|D.P.R.K|Pyongyang|Democratic People's Republic of Korea"],
        ["North Macedonia",41.6,21.6],
        ["Norway",61.4,9.7,"Norwegian|Oslo"],
        ["Oman",22.1,57.3],
        ["Pakistan",29.3,68.5,"Pakistani|Islamabad|Karachi"],
        ["Palau",7.5,134.6],
        ["Palestine",32,35.3,"Palestinian|Gaza Strip"],
        ["Panama",8.7,-80.4],
        ["Papua New Guinea",-5.7,143.9],
        ["Paraguay",-21.7,-60.1],
        ["Peru",-13,-72.9,"Peruvian"],
        ["Philippines",11.2,122.5,"Filipino|Philippine|Manila"],
        ["Poland",52,19.5,"Warsaw"],
        ["Portugal",39.6,-8.3,"Lisbon"],
        ["Qatar",25.2,51.1,"Qatari|Doha"],
        ["Republic of the Congo",0.1,15.9,"Republic of Congo|Congo-Brazzaville|Brazzaville"],
        ["Romania",45.7,25,"Romanian|Bucharest"],
        ["Russia",61.5,90,"Russian|Russian Federation|Moscow"],
        ["Rwanda",-1.9,30.1],
        ["Saint Kitts and Nevis",17.3,-62.8],
        ["Saint Lucia",13.9,-61],
        ["Saint Vincent and the Grenadines",13.1,-61.3],
        ["Samoa",-13.6,-172.4],
        ["San Marino",43.9,12.4],
        ["São Tomé and Príncipe",1,7,"Sao Tome and Principe"],
        ["Saudi Arabia",23.8,44.7,"Saudi|Riyadh"],
        ["Senegal",15.1,-14.8],
        ["Serbia",44.2,20.8,"Serbian|Belgrade"],
        ["Seychelles",-4.7,55.5],
        ["Sierra Leone",8.6,-11.8],
        ["Singapore",1.4,103.8,"Singaporean"],
        ["Slovakia",48.7,19],
        ["Slovenia",46.1,14.9],
        ["Solomon Islands",-8,159.2],
        ["Somalia",3.6,45.2],
        ["South Africa",-29.7,23.7,"South African|Johannesburg|Pretoria|Cape Town"],
        ["South Korea",36.4,128.1,"South Korean|Republic of Korea|Seoul"],
        ["South Sudan",7.2,30.4,"South Sudanese|Juba"],
        ["Spain",40.1,-3.5,"Madrid|Barcelona|España"],
        ["Sri Lanka",7.6,80.7,"Sri Lankan"],
        ["Sudan",16.3,29.3,"Sudanese|Khartoum"],
        ["Suriname",4.1,-55.9],
        ["Sweden",62.4,16.2,"Swedish|Stockholm"],
        ["Switzerland",46.7,7.5,"Swiss|Zurich|Zürich"],
        ["Syria",35,38.3,"Syrian|Damascus"],
        ["Taiwan",23.7,120.9,"Taiwanese|Taipei"],
        ["Tajikistan",38.2,72.6],
        ["Tanzania",-6.1,35,"Tanzanian"],
        ["Thailand",15.5,101.1,"Thai|Bangkok"],
        ["Togo",8.8,1.1],
        ["Tonga",-21.2,-175.2],
        ["Trinidad and Tobago",11,-60.9],
        ["Tunisia",33.7,9],
        ["Turkey",39.3,34.5,"Türkiye|Turkiye|Turkish|Ankara|Istanbul"],
        ["Turkmenistan",39.9,58.7],
        ["Tuvalu",-8.5,179.2],
        ["Uganda",2,32.9,"Ugandan|Kampala"],
        ["Ukraine",49.7,32.1,"Ukrainian|Kyiv|Kiev"],
        ["United Arab Emirates",23.5,54.5,"UAE|U.A.E|Dubai|Abu Dhabi|Emirati"],
        ["United Kingdom",54.4,-2.1,"UK|U.K|Britain|British|Great Britain|England|Scotland|Wales|Northern Ireland|London|Edinburgh"],
        ["United States",39.5,-97.5,"US|U.S|USA|U.S.A|United States of America|Washington DC|Washington D.C|New York City|San Francisco|Los Angeles"],
        ["Uruguay",-33,-56],
        ["Uzbekistan",41.7,64],
        ["Vanuatu",-15.4,166.9],
        ["Vatican City",41.9,12.5,"Holy See|Vatican"],
        ["Venezuela",7.2,-64.6,"Venezuelan|Caracas"],
        ["Vietnam",21.7,105.4,"Viet Nam|Vietnamese|Hanoi|Ho Chi Minh City"],
        ["Yemen",15.3,45.9,"Yemeni"],
        ["Zambia",-14.7,26.4],
        ["Zimbabwe",-18.9,29.9]
    ];

    const dictionary = new Map();
    const acronyms = new Set();
    for (const [name, lat, lon, aliases] of places) {
        const place = {name, lat, lon};
        const names = aliases ? aliases.split('|') : [];
        // Names shared with US states or people need additional context.
        if (name === 'Jordan' || name === 'Chad') {
            names.push('in ' + name, 'across ' + name);
        } else if (name !== 'Georgia') names.push(name);
        for (const word of names) {
            const key = word.toLowerCase();
            dictionary.set(key, place);
            if (/^[A-Z.]+$/.test(word)) acronyms.add(key);
        }
    }

    // A longer name consumes the entire phrase, e.g. "South Sudan" or
    // "Papua New Guinea". Skip some other phrases that contain location names.
    for (const key of ['new mexico', 'new england', 'american samoa', 'indian ocean',
        'east china sea', 'south china sea', 'guinea pig', 'guinea pigs', 'guinea fowl',
        'guinea worm', 'cold turkey', 'roast turkey', 'turkey sandwich', 'fine china',
        'british columbia', 'british virgin islands', 'british indian ocean territory',
        'arm mali', 'mali gpu', 'mali graphics', 'native american indian']) {
        dictionary.set(key, null);
    }

    const alternatives = [...dictionary.keys()].sort((a,b) => b.length - a.length)
        .map(key => key.replaceAll('.', '\\.')).join('|');
    const pattern = new RegExp('(?<![\\p{L}\\p{M}\\p{N}_@])(?:' + alternatives + ')(?![\\p{L}\\p{M}\\p{N}_@])', 'giu');
    const cache = new WeakMap();

    function mentions(story) {
        const {title, summary} = story;
        const cached = cache.get(story);
        if (cached && title === cached.title && summary === cached.summary) return cached.places;

        const places = new Set();
        // Keep title and summary distinct. Never use publisher, article URL,
        // IP address, or a link in the summary as evidence of a location.
        const text = ((title || '') + '\n' + (summary || ''))
            .replace(/\b(?:https?:\/\/|www\.)\S+|\b[\w.+-]+@[\w.-]+/gi, '')
            .replace(/[’‘]/g, "'").replaceAll('İ', 'I').replace(/[ \t\u00a0]+/g, ' ');
        for (const match of text.matchAll(pattern)) {
            const word = match[0], key = word.toLowerCase();
            const place = dictionary.get(key);
            if (!place) continue;
            if (acronyms.has(key) && word !== word.toUpperCase()) continue;
            if (text[match.index - 1] === '.' && /[a-z0-9]/i.test(text[match.index - 2] ?? '')) continue;
            if (text[match.index + word.length] === '.' && /[a-z0-9]/i.test(text[match.index + word.length + 1] ?? '')) continue;
            if (key === 'mali' && /^-[GT]\d/i.test(text.slice(match.index + 4, match.index + 7))) continue;
            if (key === 'turkey' && word === 'turkey') continue;
            places.add(place);
        }
        cache.set(story, {title, summary, places});
        return places;
    }

    window.locateStories = function locateStories(items) {
        const grouped = new Map();
        for (const {story} of items) {
            if (!story?.url) continue;
            for (const place of mentions(story)) {
                if (!grouped.has(place)) grouped.set(place, new Set());
                grouped.get(place).add(story.url);
            }
        }
        return Array.from(grouped, ([place, urls]) => ({...place, urls: [...urls]}))
            .sort((a,b) => b.urls.length - a.urls.length || a.name.localeCompare(b.name));
    };
})();
