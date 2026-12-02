// JS interop pro Blazor: localStorage a stažení souboru.
window.budgetStorage = {
  load(key) {
    try {
      return window.localStorage.getItem(key);
    } catch {
      return null; // soukromé okno nebo zakázané úložiště – aplikace poběží bez ukládání
    }
  },
  save(key, value) {
    try {
      window.localStorage.setItem(key, value);
    } catch (e) {
      console.warn('Nelze uložit data do localStorage', e);
    }
  },
};

window.budgetFiles = {
  download(fileName, content, mimeType) {
    const blob = new Blob([content], { type: mimeType });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = fileName;
    document.body.appendChild(a);
    a.click();
    a.remove();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  },
};
