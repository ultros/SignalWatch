// Run with node verification/locations/check.cjs. No packages or network required.
const assert = require('node:assert/strict');
global.window = {};
require('../../Web/locations.js');
const locate = window.locateStories;
const row = (title, summary = '', url = 'article') => ({ story: { title, summary, url } });

function expect(title, countries, summary) {
    assert.deepEqual(locate([row(title, summary)]).map(c => c.name).sort(), countries.sort(), title);
}

expect('Meet us at the summit. Tell Us how you use USB and USAID.', []);
expect('In the U.S., UK and China', ['United States', 'United Kingdom', 'China']);
expect("Japan’s proposal gains support in the U.K. and U.S.A.", ['Japan', 'United Kingdom', 'United States']);
expect('USA / Seoul / UK-based researchers / North Korea', ['United States', 'South Korea', 'United Kingdom', 'North Korea']);
expect('DPRK and Republic of Korea', ['North Korea', 'South Korea']);
expect('Democratic People’s Republic of Korea', ['North Korea']);
expect('Investments discussed in Brazil, INDIA and Türkiye', ['Brazil', 'India', 'Turkey']);
expect('İstanbul welcomes summit visitors', ['Turkey']);
expect('Report on Germany and the Netherlands', ['Germany', 'Netherlands', 'Kenya'], 'Released in Nairobi');
expect('Côte d’Ivoire joins Guinea-Bissau', ['Ivory Coast', 'Guinea-Bissau']);
expect('Papua New Guinea, South Sudan and Northern Ireland', ['Papua New Guinea', 'South Sudan', 'United Kingdom']);
expect('Refugee funding for the Democratic Republic of Congo', ['Democratic Republic of the Congo']);
expect('New England, New Mexico and British Columbia', []);
expect('Georgia Tech, Jim Jordan, and Chad Smith', []);
expect('Researchers in Tbilisi, Amman and N’Djamena', ['Georgia', 'Jordan', 'Chad']);
expect('New Mali-G76 and Arm Mali GPU', []);
expect('A turkey, guinea pigs, the Indian Ocean, east China Sea and fine china', []);
expect('mail@uk.org, EXAMPLE.US, china.org and https://example.org/France/US', []);
expect('AUS123, Russiaabc, abc中国China, 日本UK, _US_ and X_Italy', []);
expect('United', [], 'States');
assert.deepEqual(locate([{ story: { publisher: 'Canada Reports', url: 'https://example.org/China' } }]), []);
assert.deepEqual(locate([]), []);

const data = [row('US and USA', 'United States', 'first'), row('U.S.A.', '', 'second'), row('USA', '', 'first')];
assert.deepEqual(locate(data), [{ name: 'United States', lat: 39.5, lon: -97.5, urls: ['first', 'second'] }]);
data[1].story.summary = 'and the UK';
assert.deepEqual(locate(data).map(c => c.name), ['United States', 'United Kingdom']);
assert.deepEqual(locate([data[0]]).map(c => c.urls), [['first']]);

const stories = Array.from({ length: 5000 }, (_, index) => row(
    'New UK report on digital privacy and emerging technology',
    'The researchers published a comprehensive evaluation and will present their preliminary results at the annual summit. '.repeat(6)
        + 'Representatives of South Korea and Singapore will attend.', String(index)));
console.time('5,000 stories');
const locations = locate(stories);
console.timeEnd('5,000 stories');
assert.equal(locations.length, 3);
assert.ok(locations.every(loc => loc.urls.length === stories.length));
console.time('cached filter');
assert.ok(locate(stories.slice(1)).every(loc => loc.urls.length === 4999));
console.timeEnd('cached filter');
console.log('All country mention checks passed');
