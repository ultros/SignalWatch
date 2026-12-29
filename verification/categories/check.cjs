// Run with node verification/categories/check.cjs. No network or dependencies.
const assert = require('node:assert/strict');
global.window = {};
require('../../Web/category-match.js');
const index = window.indexCategories;
const row = (url, title, summary = '', publisher = '', topics = [], terms = []) =>
    ({ story: { url, title, summary, publisher }, topics, terms });
const category = (id, keywords, included = [], excluded = []) => ({ id, keywords, included, excluded });

function expect(title, keywords, expected) {
    const item = row('story', title);
    const group = index([item], [category(1, keywords)]).get(1);
    assert.deepEqual(group.matches.get('story') ?? [], expected, title);
    assert.deepEqual(group.items, expected.length ? [item] : []);
}

expect('Trail, RAID, OpenAI, AI2, AI_Kit, _AI, AI日本, ЯAI, 𐐀AI and AI𐐀', ['AI'], []);
expect('AI, ai and Ai. AI!', ['AI'], ['AI']);
expect('AI — based analytics', ['AI based'], ['AI based']);
expect('Machine–learning for AI-based products', ['AI based', 'machine learning', 'Ai'],
    ['AI based', 'machine learning', 'Ai']);
expect('Zero day updates\tfor\ncafé’s users', ['CAFE\u0301\'s', 'zero-day', 'updates  for'],
    ['CAFE\u0301\'s', 'zero-day', 'updates  for']);
expect('Україна, Σίσυφος, 日本, İSTANBUL', ['УКРАЇНА', 'ΣΊΣΥΦΟΣ', '日本', 'istanbul'],
    ['УКРАЇНА', 'ΣΊΣΥΦΟΣ', '日本', 'istanbul']);
expect('New C++ and C# releases, .NET, node.js', ['C', 'C#', 'C++', '.net', 'node.js', 'nodeXjs'],
    ['C#', 'C++', '.net', 'node.js']);
expect('C+++ C++20 C#3', ['C++', 'C#', 'C'], []);
expect('cloud security and security', ['security', 'cloud', 'cloud security', 'cloud'],
    ['security', 'cloud', 'cloud security']);
expect('aaaab X hello', ['(a+)+b', 'a.*b', '[X]', 'hello$', '', '  '], []);
expect('New hardware: ⚡ and .*', ['.*', '++', '⚡'], ['.*', '⚡']);
expect('Text <b>AI</b> (a+)+b 1|2', ['<b>AI</b>', '(a+)+b', '1|2'], ['<b>AI</b>', '(a+)+b', '1|2']);
expect('constructor __proto__ toString', ['constructor', '__proto__', 'tostring'],
    ['constructor', '__proto__', 'tostring']);

const feed = [
    row('https://example.org/ai', 'Cloud', 'Security and research', 'First Press', ['Tech', 'Hardware'], ['Chip', 'Wearables']),
    row('manual', 'Weather'),
    row('skip', 'AI research'),
    row('next', 'AI'),
    row('both', 'World news')
];
const rules = [
    category(27, ['AI', 'research'], ['manual', 'both'], ['skip', 'both']),
    category(8, ['cloud security', 'tech hardware', 'chip wearables', 'cloud', 'First press', 'hardware', 'chip']),
    category(15, [], ['skip']),
    category(10, [], [], ['next'])
];
const groups = index(feed, rules);
assert.deepEqual([...groups.keys()], [27, 8, 15, 10]);
assert.deepEqual(groups.get(27).items, [feed[0], feed[1], feed[3], feed[4]]);
assert.deepEqual(groups.get(27).included, new Set(['manual', 'both']));
assert.deepEqual(groups.get(27).excluded, new Set(['skip', 'both']));
assert.deepEqual([...groups.get(27).matches], [
    [feed[0].story.url, ['research']], ['skip', ['AI', 'research']], ['next', ['AI']]
]);
assert.deepEqual(groups.get(8).matches.get(feed[0].story.url), ['cloud', 'First press', 'hardware', 'chip']);
assert.deepEqual(groups.get(15).items, [feed[2]]);
assert.deepEqual(groups.get(10).items, []);
assert.deepEqual(index(feed, []), new Map());
assert.deepEqual(index([], rules).get(27).items, []);

// Recalculate when an old story changes, a rule is removed or a new scan adds stories.
feed[0].story.summary = 'No other details';
feed.push(row('added', 'New AI update'));
assert.deepEqual(index(feed, rules).get(27).items, [feed[1], feed[3], feed[4], feed[5]]);
rules[0].keywords = [];
assert.deepEqual(index(feed, rules).get(27).items, [feed[1], feed[4]]);

const stories = Array.from({ length: 5000 }, (_, i) =>
    row(String(i), 'Information security and technology report ' + i,
        'An independent publisher describes a change in data center facilities and digital privacy. '.repeat(8),
        'Newsroom ' + i % 12, ['Hardware'], ['Power grids']));
const many = Array.from({ length: 12 }, (_, i) =>
    category(i, ['Newsroom ' + i, ...Array.from({ length: 10 }, (_, k) => 'Keyword ' + i + ' topic ' + k)]));
console.time('5,000 stories, 132 keywords');
const results = index(stories, many);
console.timeEnd('5,000 stories, 132 keywords');
for (let i = 0; i < many.length; i++)
    assert.deepEqual(results.get(i).items, stories.filter((_, j) => j % 12 === i));
console.log('All category matching checks passed');
