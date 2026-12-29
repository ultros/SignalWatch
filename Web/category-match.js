(() => {
    'use strict';

    // Keep punctuation such as C++, C#, .NET and node.js literal. As with the
    // watchlist, a dash between words can stand for a space in a phrase.
    function normalize(text) {
        return text.normalize('NFC').toLowerCase()
            .replace(/ς/g, 'σ').replace(/i\u0307/g, 'i')
            .replace(/[’‘]/g, "'").replace(/[\u2010-\u2015]/g, '-')
            .replace(/\s+/gu, ' ').trim()
            .replace(/(?<=[\p{L}\p{M}\p{N}]) ?- ?(?=[\p{L}\p{N}])/gu, ' ');
    }

    const wordChar = /[\p{L}\p{M}\p{N}_]/uy;
    function wordAt(text, position) {
        if (position < 0 || position >= text.length) return false;
        wordChar.lastIndex = position;
        return wordChar.test(text);
    }

    function wholePhrase(text, phrase, start) {
        if (start < 0 || !text.startsWith(phrase, start)) return false;
        const end = start + phrase.length;
        if (wordAt(text, start - 1) || wordAt(text, end)) return false;
        // Searching for the language C should not collect C++ or C#.
        return text[end] !== '#' && !text.startsWith('++', end)
            && !(text[end] === '+' && text[end - 1] === '+');
    }

    window.indexCategories = function indexCategories(items, categories) {
        const result = new Map(), rules = [], byWord = new Map(), symbols = new Set();
        if (!categories.length) return result;
        const words = /[\p{L}\p{M}\p{N}_]+/gu;
        for (const category of categories) {
            const group = {
                items: [], included: new Set(category.included),
                excluded: new Set(category.excluded), matches: new Map()
            };
            result.set(category.id, group);
            const keywords = [];
            for (const label of new Set(category.keywords)) {
                const phrase = normalize(label);
                // Use one long word as a lookup key. User input never becomes
                // a regular expression, and overlapping phrases can both match.
                let anchor;
                for (const part of phrase.matchAll(words))
                    if (!anchor || part[0].length > anchor[0].length) anchor = part;
                if (!phrase || phrase.includes('\0')) continue;
                keywords.push({ label, phrase });
                if (!anchor) {
                    symbols.add(phrase);
                    continue;
                }
                if (!byWord.has(anchor[0])) byWord.set(anchor[0], new Map());
                byWord.get(anchor[0]).set(phrase, anchor.index);
            }
            rules.push({ group, keywords });
        }

        const found = new Set();
        for (const item of items) {
            const { url, title, summary, publisher } = item.story;
            found.clear();
            if (byWord.size || symbols.size) {
                // No phrase can span fields or two separate topics.
                const text = normalize([title, summary, publisher, ...(item.topics ?? []), ...(item.terms ?? []), ...(item.fields ?? [])].join('\0'));
                for (const phrase of symbols) {
                    for (let p = text.indexOf(phrase); p >= 0; p = text.indexOf(phrase, p + 1)) {
                        if (wholePhrase(text, phrase, p)) { found.add(phrase); break; }
                    }
                }
                let word;
                while ((word = words.exec(text))) {
                    const candidates = byWord.get(word[0]);
                    if (!candidates) continue;
                    for (const [phrase, offset] of candidates)
                        if (!found.has(phrase) && wholePhrase(text, phrase, word.index - offset)) found.add(phrase);
                }
            }
            for (const { group, keywords } of rules) {
                const { included, excluded, matches } = group;
                if (found.size) {
                    for (const { label, phrase } of keywords) {
                        if (!found.has(phrase)) continue;
                        if (!matches.has(url)) matches.set(url, []);
                        matches.get(url).push(label);
                    }
                }
                if (included.has(url) || (matches.has(url) && !excluded.has(url))) group.items.push(item);
            }
        }
        return result;
    };
})();
