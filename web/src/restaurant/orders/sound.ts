const KEY = "ra.sound";

/** The sound preference survives page reloads. Off by default: browsers only allow sound after a click. */
export function loadSoundEnabled(): boolean {
  return localStorage.getItem(KEY) === "on";
}

export function saveSoundEnabled(on: boolean): void {
  localStorage.setItem(KEY, on ? "on" : "off");
}

/** A short two-tone beep made in the browser (no sound file needed). */
export function playNewOrderSound(): void {
  const AudioCtx = window.AudioContext;
  if (!AudioCtx) return;
  const ctx = new AudioCtx();
  [0, 0.2].forEach((start, i) => {
    const osc = ctx.createOscillator();
    const gain = ctx.createGain();
    osc.frequency.value = i === 0 ? 880 : 1320;
    gain.gain.setValueAtTime(0.25, ctx.currentTime + start);
    gain.gain.exponentialRampToValueAtTime(0.001, ctx.currentTime + start + 0.18);
    osc.connect(gain).connect(ctx.destination);
    osc.start(ctx.currentTime + start);
    osc.stop(ctx.currentTime + start + 0.2);
  });
  setTimeout(() => void ctx.close(), 600);
}
