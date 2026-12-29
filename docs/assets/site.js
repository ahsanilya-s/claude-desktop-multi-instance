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
