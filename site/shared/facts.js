// Facts every site version shows. Change them here, not in the pages: each page
// has the same text written in, and this script fills [data-fact] and
// [data-fact-href] elements from it. The Pages workflow sets `version` from
// the latest release on every deploy, so a release needs no edit here.
window.FACTS = {
  name: "OpenBoard",
  version: "0.1.0",
  windowsMin: "Windows 10 (2004) or later",
  accounts: "0",
  repo: "https://github.com/igorsyrbu/openboard",
  // The release workflow attaches copies without the version to every release, so these never change.
  windows: "https://github.com/igorsyrbu/openboard/releases/latest/download/OpenBoard-windows-x64.zip",
  windowsArm: "https://github.com/igorsyrbu/openboard/releases/latest/download/OpenBoard-windows-arm64.zip",
  releases: "https://github.com/igorsyrbu/openboard/releases",
  donate: "https://ko-fi.com/igorrivera",
  build: "https://github.com/igorsyrbu/openboard#build-from-source",
  license: "https://github.com/igorsyrbu/openboard/blob/main/LICENSE",
};

(() => {
  const facts = window.FACTS;
  const fill = () => {
    for (const el of document.querySelectorAll("[data-fact]")) {
      const value = facts[el.dataset.fact];
      if (value !== undefined) el.textContent = value;
    }
    for (const el of document.querySelectorAll("[data-fact-href]")) {
      const value = facts[el.dataset.factHref];
      if (value !== undefined) el.setAttribute("href", value);
    }
  };
  if (document.readyState === "loading") document.addEventListener("DOMContentLoaded", fill);
  else fill();
})();
