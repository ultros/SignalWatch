// Run with node verification/reports/check.cjs. Uses local scripts and synthetic headlines only.
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');

// Exercise the real UI helpers and report page without a browser, file dialog or network.
const drawn = [], sent = [], popup = [], opened = [], errors = [];
const canvas = {
    scale() {}, beginPath() {}, arc() {}, roundRect() {}, fill() {},
    measureText: s => ({ width: [...s].length * 10 }),
    fillText: (s, x, y, width) => drawn.push({ s, x, y, width })
};
class Element {
    constructor(tag) { this.tag = tag; this.children = []; this.attributes = {}; }
    setAttribute(key, val) { this.attributes[key] = val; }
    append(...children) { this.children.push(...children); }
    replaceChildren(...children) { this.children = children; }
    focus() {}
    click() { if (!this.disabled) this.onclick(); }
    getContext() { return canvas; }
    toDataURL() { return 'data:image/png;base64,TEST'; }
    get text() { return this.children.map(n => n instanceof Element ? n.text : n).join(''); }
}
function all(root) {
    if (Array.isArray(root)) return root.flatMap(all);
    return root instanceof Element ? [root, ...all(root.children)] : [];
}
const button = (root, name) => {
    const match = all(root).find(n => n.tag === 'button' && (n.text === name || n.attributes['aria-label'] === name));
    assert.ok(match, 'Missing button ' + name);
    return match;
};
const selections = root => all(root).filter(n => n.tag === 'select');
const inputs = root => all(root).filter(n => n.tag === 'input');
const sample = (title, i) => ({
    score: 90 - i, terms: [], topics: [], story: {
        url: 'https://example.test/' + i, title, published: new Date().toISOString(),
        summary: '', publisher: 'Wire ' + i, saved: i === 1
    }
});
const items = [
    'Road contract worth up to $3 million', 'New $45M contract for buses', 'City awards US$55M for transit',
    'Firm wins contract worth €39M', 'Contract worth £12,500', 'Contract worth $3M or $5M with renewals',
    'Bid for rail contract', 'Housing contract for $14M', 'Producer wins A$800M contract',
    'NEW  $45M CONTRACT FOR BUSES'
].map(sample);
const data = { result: { items, trends: [] }, byUrl: new Map(items.map(i => [i.story.url, i])) };
let page, api;
const context = vm.createContext({
    data, library: { categories: [] }, groupById: () => null,
    Option: class Option { constructor(text, value) { this.text = text; this.value = value; } },
    document: { createElement: tag => new Element(tag), createElementNS: (_, tag) => new Element(tag) },
    window: { chrome: { webview: { postMessage: m => sent.push(m) } } },
    modal: (...children) => popup.splice(0, popup.length, ...children),
    closeDialog: () => popup.splice(0), toast: msg => errors.push(msg),
    showStory: url => opened.push(url), storyTarget: b => b, keywordTarget: b => b,
    contextual: (n, fn) => { n.menu = fn; return n; },
    render: () => { drawn.length = 0; page = api.reportPage(); }
});
const source = name => fs.readFileSync(path.join(__dirname, '../../Web', name), 'utf8');
vm.runInContext(source('ui.js'), context);
vm.runInContext(source('reports.js'), context);
api = vm.runInContext('({reportOptions,reportDraft,reportPrice,reportRows,reportPage})', context);
const { reportOptions: options, reportDraft: draft, reportPrice, reportRows } = api;

const valid = [
    ['City awards up to $500M for transit', '$', 500000000, 'Up to $500M'],
    ['Company secures contract worth €15.2 million', '€', 15200000, '€15.2M'],
    ['Supplier wins £15-million contract', '£', 15000000, '£15M'],
    ['Bridge contract valued at up to €145M', '€', 145000000, 'Up to €145M'],
    ['Transit tender issued for up to €20 million', '€', 20000000, 'Up to €20M'],
    ['Company secures 2.1 billion euros contract', '€', 2100000000, '€2.1B'],
    ['Approx. £52,000 contract awarded', '£', 52000, 'About £52K'],
    ['Agency awards at least GBP 1.25 million for computing', '£', 1250000, 'At least £1.25M'],
    ['Firm wins new US$510.28M contract', 'USD', 510280000, 'US$510.28M'],
    ['City awards USD 10 million contract for 2 years', 'USD', 10000000, 'US$10M'],
    ['City awards $10 million USD contract', 'USD', 10000000, 'US$10M'],
    ['Provider wins contract for GBP10 million', '£', 10000000, '£10M'],
    ['City enters $999,999,999 contract', '$', 999999999, '$999,999,999'],
    ['City awards $22,350.85 for public transport', '$', 22350.85, '$22,350.85'],
    ['Supplier wins estimated €1.2bn infrastructure contract', '€', 1200000000, 'About €1.2B']
];
for (const [title, symbol, amount, metric] of valid) {
    const result = reportPrice(title);
    assert.ok(result, title);
    assert.deepEqual([result.symbol, result.amount, result.metric], [symbol, amount, metric], title);
}
const skipped = [
    'Award includes $5 million and €2 million', 'Contract worth £2M–£4M', 'Contract worth €5 to 10 million',
    'City awards $3-7 million for transit', 'Transit contract $3 million (up to $6M)', 'Contract for 0 dollars',
    'Contract worth €2,5 million', 'Contract for €2.500', 'Contract for $2,34,567', 'New $1.2.3 million contract',
    'Contract worth CA$7 million', 'Rail contract for C$12M', 'Firm wins CAD $4M contract',
    'City awards AU $100 million contract', 'City awards $100M GBP', 'City awards £100M USD',
    'Company wins $7 crore contract', 'Agency awards €200 millions contract', 'Contract for £55k per unit',
    'Contract for £55k/year', 'Agency awards $120 million annual contract', 'New $3M budget for contracts',
    '€30M in sales after contract announcement', '£200m permit issued due to contract',
    'Road authority considers $5 million', 'Today’s $60M headline', '€400 million saved before next tender',
    'Contract award for USD 999999999999999999999999', 'Contract worth $50M+'
];
for (const title of skipped) assert.equal(reportPrice(title), undefined, title);

Object.assign(options, { kind: 'awards', range: '0', currency: '$' });
const figures = () => Array.from(reportRows(), r => r.metric);
assert.deepEqual(figures(), ['$45M', '$14M', 'Up to $3M']);
options.currency = 'USD'; assert.deepEqual(figures(), ['US$55M']);
options.currency = '€'; assert.deepEqual(figures(), ['€39M']);
options.currency = '£'; assert.deepEqual(figures(), ['£12.5K']);
options.currency = ''; options.query = 'renewals'; assert.deepEqual(figures(), ['—']);
options.kind = 'saved'; options.query = ''; assert.deepEqual(figures(), ['89']);
options.kind = 'awards'; options.currency = '€';
context.render();
assert.ok(drawn.some(d => d.s === '€39M'));
button(page, 'Export PNG').click();
assert.equal(sent[0].op, 'png');
assert.equal(sent[0].base64, 'TEST');
button(page, 'Edit as custom ranking').click();
assert.equal(options.kind, 'custom');
assert.equal(draft.rows[0].source, items[3].story.url);
assert.equal(button(page, 'Export PNG').disabled, true);
button(page, 'Review original source').click();
assert.equal(opened[0], items[3].story.url);
button(page, draft.rows[0].name).click();
inputs(popup)[0].value = '   ';
button(popup, 'Confirm row').click();
assert.equal(errors.length, 1);
assert.equal(draft.rows[0].reviewed, false);
inputs(popup)[0].value = 'Reviewed vendor';
button(popup, 'Confirm row').click();
assert.equal(button(page, 'Export PNG').disabled, false);
assert.equal(items[3].story.title, 'Firm wins contract worth €39M');
for (let i = 2; i <= 5; i++) {
    button(page, 'Add row').click();
    const fields = inputs(popup);
    ['Vendor ' + i, '<b>Local source</b>', 'Up to €' + i + 'M', 'Contract ceiling'].forEach((v, j) => fields[j].value = v);
    button(popup, 'Confirm row').click();
}
assert.equal(draft.rows.length, 5);
assert.ok(drawn.some(d => d.s === 'Top 5 Contracts & awards'));
assert.ok(!all(page).some(n => n.tag === 'button' && n.text === 'Add row'));
assert.ok(drawn.some(d => d.s === 'Up to'));
assert.ok(drawn.some(d => d.s === '<b>Local source</b>'));
const reorder = selections(page).at(-1);
reorder.value = '0'; reorder.onchange();
assert.equal(draft.rows[0].name, 'Vendor 5');
button(page, 'Remove row 2').click();
button(popup, 'Remove').click();
assert.equal(draft.rows.length, 4);
assert.ok(drawn.some(d => d.s === 'Top 4 Contracts & awards'));
data.result.items = []; data.byUrl.clear(); context.render();
assert.equal(reportRows().length, 4);
button(page, 'Export PNG').click();
assert.equal(sent.length, 2);
console.log(valid.length + ' price cases, ' + skipped.length + ' omissions, sorting, review, editing, reorder, removal and export passed.');
