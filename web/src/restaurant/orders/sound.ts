const KEY = "ra.sound";

/** The sound preference survives page reloads. Off by default. */
export function loadSoundEnabled(): boolean {
  return localStorage.getItem(KEY) === "on";
}

export function saveSoundEnabled(on: boolean): void {
  localStorage.setItem(KEY, on ? "on" : "off");
}

// One shared audio context for the page. Browsers create it "suspended" until the user clicks somewhere on the page
// (autoplay policy), so after a reload the beep stays silent until unlockSound() runs inside a click.
let context: AudioContext | null = null;

function audio(): AudioContext | null {
  const AudioCtx = window.AudioContext;
  if (!AudioCtx) return null;
  context ??= new AudioCtx();
  return context;
}

/** True when a beep would actually be heard. */
export function isSoundUnlocked(): boolean {
  return audio()?.state === "running";
}

/** Call from a click/tap handler: lets the page play sound from now on. */
export async function unlockSound(): Promise<void> {
  const ctx = audio();
  if (ctx && ctx.state !== "running") await ctx.resume();
}

/** A short two-tone beep made in the browser (no sound file needed). */
export function playNewOrderSound(): void {
  const ctx = audio();
  if (!ctx) return;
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
}

export function resetSoundForTests(): void {
  context = null;
}
