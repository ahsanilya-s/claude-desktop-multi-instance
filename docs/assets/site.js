// Adds a Copy button to each code block. The pages work without it.
document.querySelectorAll('pre').forEach(function (pre) {
  var code = pre.querySelector('code');
  if (!code || !navigator.clipboard) return;
  var box = document.createElement('div');
  var button = document.createElement('button');
  box.className = 'code';
  button.type = 'button';
  button.className = 'copy';
  button.textContent = 'Copy';
  button.setAttribute('aria-live', 'polite');
  button.addEventListener('click', function () {
    navigator.clipboard.writeText(code.textContent).then(function () {
      button.textContent = 'Copied';
      setTimeout(function () { button.textContent = 'Copy'; }, 1500);
    }, function () {
      button.textContent = 'Select and copy';
    });
  });
  pre.parentNode.insertBefore(box, pre);
  box.appendChild(pre);
  box.appendChild(button);
});

// A field above a list: only the rows with all the typed words stay. Without scripts the whole list is there.
// A row that says "any language" stays for each of these.
(function () {
  var table = document.querySelector('main[data-list] table');
  if (!table) return;
  var rows = Array.prototype.slice.call(table.tBodies[0].rows);
  var languages = ' python java javascript typescript c# c++ c rust go kotlin swift php ruby ';
  var box = document.createElement('p');
  var label = document.createElement('label');
  var input = document.createElement('input');
  var count = document.createElement('span');
  box.className = 'filter';
  label.textContent = 'Filter';
  label.htmlFor = input.id = 'filter';
  input.type = 'search';
  input.placeholder = 'one or more words, such as Windows';
  input.autocomplete = 'off';
  count.className = 'note';
  count.setAttribute('aria-live', 'polite');
  function update() {
    var words = input.value.toLowerCase().split(/\s+/).filter(Boolean);
    var shown = 0;
    rows.forEach(function (row) {
      var text = row.textContent.toLowerCase();
      if (text.indexOf('any language') >= 0) text += languages;
      row.hidden = !words.every(function (w) { return text.indexOf(w) >= 0; });
      if (!row.hidden) shown++;
    });
    count.textContent = shown + ' of ' + rows.length;
  }
  input.addEventListener('input', update);
  update();
  [label, input, count].forEach(function (part) { box.appendChild(part); });
  table.parentNode.parentNode.insertBefore(box, table.parentNode);
})();
