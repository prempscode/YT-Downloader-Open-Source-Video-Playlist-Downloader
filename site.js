(() => {
  const sound = document.querySelector("#sound");
  const AudioContextConstructor = window.AudioContext || window.webkitAudioContext;
  const valley = window.fernHollowValley;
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
