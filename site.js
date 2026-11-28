(() => {
  const contactEmail = ""; // Add a public email address here to enable the contact link.
  const panels = {
    work: {
      eyebrow: "SELECTED WORK",
      title: "Work in relationship.",
      paragraphs: [
        "We shape places with living systems, local knowledge, and the long view in mind.",
        "Each project begins by listening to a site's ecology and the people who call it home.",
      ],
    },
    about: {
      eyebrow: "A LITTLE ABOUT US",
      title: "Design that gives back.",
      paragraphs: [
        "Fernhollow is a regenerative design studio exploring a more generous relationship between people and place.",
        "We bring landscape, material, and community into one evolving conversation.",
      ],
    },
    journal: {
      eyebrow: "FIELD NOTES · 01",
      title: "Let a place lead.",
      paragraphs: [
        "Before drawing a line, spend time noticing what is already happening: where water rests, what is in bloom, and where people naturally gather.",
        "Good design can begin with paying attention.",
      ],
    },
    contact: {
      eyebrow: "START A CONVERSATION",
      title: "Let's grow something.",
      paragraphs: [
        "Have a place, a question, or an idea on your mind? We would love to hear what you are imagining.",
      ],
    },
  };

  const dialog = document.querySelector("#info-dialog");
  const dialogEyebrow = document.querySelector("#dialog-eyebrow");
  const dialogTitle = document.querySelector("#dialog-title");
  const dialogCopy = document.querySelector("#dialog-copy");
  const dialogContact = document.querySelector("#dialog-contact");

  function openPanel(name) {
    const panel = panels[name];
    if (!panel || !dialog || !dialogEyebrow || !dialogTitle || !dialogCopy) return;
    dialogEyebrow.textContent = panel.eyebrow;
    dialogTitle.textContent = panel.title;
    dialogCopy.replaceChildren(...panel.paragraphs.map((text) => {
      const paragraph = document.createElement("p");
      paragraph.textContent = text;
      return paragraph;
    }));
    if (name === "contact" && !contactEmail) {
      const note = document.createElement("p");
      note.textContent = "A public contact address has not been added to this preview yet.";
      dialogCopy.append(note);
    }

    if (dialogContact) {
      if (name === "contact" && contactEmail) {
        dialogContact.href = `mailto:${contactEmail}`;
        dialogContact.textContent = `Write to ${contactEmail}`;
        dialogContact.hidden = false;
      } else {
        dialogContact.hidden = true;
        dialogContact.removeAttribute("href");
      }
    }

    if (!dialog.open) dialog.showModal();
  }

  document.querySelectorAll("[data-panel]").forEach((control) => {
    control.addEventListener("click", (event) => {
      event.preventDefault();
      openPanel(control.dataset.panel);
    });
  });

  if (dialog) {
    dialog.addEventListener("click", (event) => {
      if (event.target === dialog) dialog.close();
    });
  }

  const valley = window.fernHollowValley;
  const go = document.querySelector("#go");
  if (go && valley) {
    go.addEventListener("pointerenter", valley.startHoverTransition);
    go.addEventListener("pointerleave", valley.stopHoverTransition);
    go.addEventListener("focus", valley.startHoverTransition);
    go.addEventListener("blur", valley.stopHoverTransition);
  }

  const sound = document.querySelector("#sound");
  const AudioContextConstructor = window.AudioContext || window.webkitAudioContext;
  let audioContext;
  let masterGain;
  let filter;

  function updateSound(enabled) {
    if (!sound) return;
    sound.setAttribute("aria-pressed", String(enabled));
    sound.setAttribute("aria-label", enabled ? "Turn ambient sound off" : "Turn ambient sound on");
    sound.title = enabled ? "Turn ambient sound off" : "Turn ambient sound on";
  }

  function setMuffle(muffled) {
    if (!audioContext || !filter) return;
    const now = audioContext.currentTime;
    filter.frequency.cancelScheduledValues(now);
    filter.frequency.setTargetAtTime(muffled ? 240 : 780, now, .35);
  }

  async function toggleSound() {
    if (!sound || !AudioContextConstructor) return;
    try {
      if (!audioContext) {
        audioContext = new AudioContextConstructor();
        filter = audioContext.createBiquadFilter();
        filter.type = "lowpass";
        filter.frequency.value = 780;
        masterGain = audioContext.createGain();
        masterGain.gain.value = 0;
        filter.connect(masterGain);
        masterGain.connect(audioContext.destination);

        for (const [frequency, volume] of [[110, .032], [164.81, .018], [220, .009]]) {
          const oscillator = audioContext.createOscillator();
          const voiceGain = audioContext.createGain();
          oscillator.type = "sine";
          oscillator.frequency.value = frequency;
          voiceGain.gain.value = volume;
          oscillator.connect(voiceGain);
          voiceGain.connect(filter);
          oscillator.start();
        }
      }

      await audioContext.resume();
      const enabled = sound.getAttribute("aria-pressed") !== "true";
      masterGain.gain.cancelScheduledValues(audioContext.currentTime);
      masterGain.gain.setTargetAtTime(enabled ? 1 : 0, audioContext.currentTime, .35);
      updateSound(enabled);
      setMuffle(Boolean(valley && valley.isTransitioning && valley.isTransitioning()));
    } catch (error) {
      console.error("Could not start ambient sound:", error);
      sound.title = "Ambient sound could not start in this browser";
      sound.setAttribute("aria-label", sound.title);
    }
  }

  if (sound) {
    if (!AudioContextConstructor) {
      sound.disabled = true;
      sound.title = "Ambient sound is not supported in this browser";
      sound.setAttribute("aria-label", sound.title);
    } else {
      sound.addEventListener("click", toggleSound);
    }
  }

  window.addEventListener("fern-hollow-transition", (event) => {
    setMuffle(Boolean(event.detail && event.detail.active));
  });
})();
