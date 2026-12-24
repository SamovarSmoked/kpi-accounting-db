const CYRILLIC_TO_LATIN_KEYMAP: Record<string, string> = {
  "й": "q", "Й": "Q",
  "ц": "w", "Ц": "W",
  "у": "e", "У": "E",
  "к": "r", "К": "R",
  "е": "t", "Е": "T",
  "н": "y", "Н": "Y",
  "г": "u", "Г": "U",
  "ш": "i", "Ш": "I",
  "щ": "o", "Щ": "O",
  "з": "p", "З": "P",
  "ф": "a", "Ф": "A",
  "і": "s", "І": "S",
  "ы": "s", "Ы": "S",
  "в": "d", "В": "D",
  "а": "f", "А": "F",
  "п": "g", "П": "G",
  "р": "h", "Р": "H",
  "о": "j", "О": "J",
  "л": "k", "Л": "K",
  "д": "l", "Д": "L",
  "ж": ";", "Ж": ":",
  "я": "z", "Я": "Z",
  "ч": "x", "Ч": "X",
  "с": "c", "С": "C",
  "м": "v", "М": "V",
  "и": "b", "И": "B",
  "т": "n", "Т": "N",
  "ь": "m", "Ь": "M",
  "ї": "]", "Ї": "}",
  "х": "[", "Х": "{",
  "є": "'", "Є": "\"",
  "э": "'", "Э": "\"",
  "ґ": "\\", "Ґ": "|",
  "ъ": "]", "Ъ": "}"
};

export function normalizeScannerInput(raw: string): string {
  const trimmed = raw.trim();
  if (!trimmed) {
    return "";
  }

  let mapped = "";
  for (const character of trimmed) {
    mapped += CYRILLIC_TO_LATIN_KEYMAP[character] ?? character;
  }

  if (/^kpiw[;^:]/i.test(mapped)) {
    mapped = `KPIW:${mapped.slice(5)}`;
  }

  return mapped;
}

export function isWorkerQrCode(value: string): boolean {
  return value.trim().toUpperCase().startsWith("KPIW:");
}

export function humanizeScanError(
  errorCode: string | null,
  fallbackMessage: string
): { title: string; detail: string } {
  switch (errorCode) {
    case "DUPLICATE_SCAN":
      return {
        title: "ВЖЕ ВІДСКАНОВАНО!",
        detail: "Ця палета вже зарахована на цій операції. Передайте її далі."
      };
    case "ROUTE_VIOLATION":
      return {
        title: "НЕ ТОЙ ПОРЯДОК ЕТАПІВ!",
        detail: fallbackMessage || "Цей виріб ще не пройшов попередній обов'язковий етап."
      };
    case "PALLET_CLOSED":
      return {
        title: "ПАЛЕТА ЗАКРИТА",
        detail: "Ця палета вже відвантажена або повністю списана у брак."
      };
    case "PACE_TOO_FAST":
      return {
        title: "ЗАНАДТО ШВИДКО",
        detail: "Зачекайте кілька секунд перед наступним сканом."
      };
    case "PACE_WINDOW_EXCEEDED":
      return {
        title: "ЛІМІТ СКАНІВ",
        detail: "Зроблено забагато сканів за хвилину. Зверніться до майстра або зачекайте."
      };
    case "ACTIVE_AUX_SESSION":
      return {
        title: "СПОЧАТКУ ЗУПИНІТЬ ЗАДАЧУ",
        detail: "У вас запущено таймер іншої роботи. Натисніть «Інша робота → Стоп»."
      };
    case "INVALID_QTY":
      return {
        title: "ПЕРЕВІРТЕ КІЛЬКІСТЬ БРАКУ",
        detail: "Кількість браку не може перевищувати доступний залишок палети."
      };
    case "INVALID_CREDENTIAL":
      return {
        title: "БЕЙДЖ НЕ РОЗПІЗНАНО",
        detail: "Відскануйте свій персональний QR-бейдж, який видав майстер."
      };
    case "NOT_FOUND":
      return {
        title: "КОД НЕ ЗНАЙДЕНО",
        detail: fallbackMessage || "Перевірте етикетку або зверніться до майстра."
      };
    default:
      return {
        title: "НЕ ВДАЛОСЯ ЗАПИСАТИ",
        detail: fallbackMessage || "Спробуйте відсканувати ще раз або покличте майстра."
      };
  }
}

export function playFeedbackTone(kind: "success" | "error" | "badge"): void {
  try {
    const AudioContextClass =
      window.AudioContext ??
      (window as unknown as { webkitAudioContext?: typeof AudioContext }).webkitAudioContext;
    if (!AudioContextClass) {
      return;
    }

    const context = new AudioContextClass();
    const oscillator = context.createOscillator();
    const gain = context.createGain();
    oscillator.connect(gain);
    gain.connect(context.destination);

    const now = context.currentTime;
    if (kind === "success") {
      oscillator.type = "sine";
      oscillator.frequency.setValueAtTime(660, now);
      oscillator.frequency.setValueAtTime(880, now + 0.08);
      gain.gain.setValueAtTime(0.08, now);
      gain.gain.exponentialRampToValueAtTime(0.001, now + 0.22);
      oscillator.start(now);
      oscillator.stop(now + 0.24);
    } else if (kind === "badge") {
      oscillator.type = "triangle";
      oscillator.frequency.setValueAtTime(520, now);
      gain.gain.setValueAtTime(0.07, now);
      gain.gain.exponentialRampToValueAtTime(0.001, now + 0.14);
      oscillator.start(now);
      oscillator.stop(now + 0.15);
    } else {
      oscillator.type = "sawtooth";
      oscillator.frequency.setValueAtTime(220, now);
      oscillator.frequency.setValueAtTime(170, now + 0.12);
      gain.gain.setValueAtTime(0.08, now);
      gain.gain.exponentialRampToValueAtTime(0.001, now + 0.3);
      oscillator.start(now);
      oscillator.stop(now + 0.32);
    }

    window.setTimeout(() => {
      void context.close().catch(() => undefined);
    }, 450);
  } catch {
    return;
  }
}
