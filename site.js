// Set this to "OWNER/REPOSITORY" for a custom domain or user site.
const configuredRepository = "OWNER/REPOSITORY";

function getRepository() {
  if (configuredRepository !== "OWNER/REPOSITORY") {
    return configuredRepository.trim().replace(/^\/|\/$/g, "");
  }

  const pagesHost = location.hostname.match(/^([a-z0-9-]+)\.github\.io$/i);
  const pathParts = location.pathname.split("/").filter(Boolean);
  if (pagesHost && pathParts.length) {
    return `${pagesHost[1]}/${pathParts[0]}`;
  }

  return "";
}

const repository = getRepository();
const validRepository = /^[A-Za-z0-9_.-]+\/[A-Za-z0-9_.-]+$/.test(repository);
const downloadUrl = `https://github.com/${repository}/releases/latest/download/YouTubeDownloader-Setup.exe`;
const releasesUrl = `https://github.com/${repository}/releases`;
const repositoryUrl = `https://github.com/${repository}`;

document.querySelectorAll("[data-download-link]").forEach((link) => {
  if (validRepository) {
    link.href = downloadUrl;
  } else {
    link.href = "#download";
    link.setAttribute("aria-disabled", "true");
    link.addEventListener("click", (event) => event.preventDefault());
  }
});

document.querySelectorAll("[data-release-link]").forEach((link) => {
  link.href = validRepository ? releasesUrl : "#download";
});

document.querySelectorAll("[data-github-link]").forEach((link) => {
  link.href = validRepository ? repositoryUrl : "#open-source";
});

const configNote = document.querySelector("#config-note");
if (!validRepository && configNote) {
  configNote.hidden = false;
}
