import { type FormEvent, useEffect, useState } from "react";
import { Lock, ShieldAlert } from "lucide-react";
import {
  ApiRequestError,
  type AuthRole,
  getRolePin,
  kpiApi,
  setRolePin
} from "../api/kpiApi";

interface RolePinGateProps {
  requiredRole: AuthRole;
  title: string;
  subtitle: string;
  onUnlocked: () => void;
  onLocked: () => void;
  isUnlocked: boolean;
}

export function RolePinGate({
  requiredRole,
  title,
  subtitle,
  onUnlocked,
  onLocked,
  isUnlocked
}: RolePinGateProps) {
  const [pinInput, setPinInput] = useState("");
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [isChecking, setIsChecking] = useState(false);

  useEffect(() => {
    const savedPin = getRolePin(requiredRole);
    if (!savedPin || isUnlocked) {
      return;
    }

    let cancelled = false;
    setIsChecking(true);
    void kpiApi
      .verifyRolePin(savedPin, requiredRole)
      .then(() => {
        if (!cancelled) {
          setErrorMessage(null);
          onUnlocked();
        }
      })
      .catch(() => {
        if (!cancelled) {
          setRolePin(requiredRole, null);
          onLocked();
        }
      })
      .finally(() => {
        if (!cancelled) {
          setIsChecking(false);
        }
      });

    return () => {
      cancelled = true;
    };
  }, [requiredRole, isUnlocked, onUnlocked, onLocked]);

  if (isUnlocked) {
    return null;
  }

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    const trimmedPin = pinInput.trim();
    if (!trimmedPin) {
      setErrorMessage("Введіть PIN-код для входу.");
      return;
    }

    setIsChecking(true);
    setErrorMessage(null);
    try {
      await kpiApi.verifyRolePin(trimmedPin, requiredRole);
      setRolePin(requiredRole, trimmedPin);
      setPinInput("");
      onUnlocked();
    } catch (error) {
      setRolePin(requiredRole, null);
      if (error instanceof ApiRequestError) {
        if (error.statusCode === 429) {
          setErrorMessage(error.message);
        } else if (error.statusCode === 403) {
          setErrorMessage("Недостатньо прав. Цей PIN не підходить для ролі адміністратора.");
        } else {
          setErrorMessage(error.message || "Невірний PIN-код.");
        }
      } else {
        setErrorMessage("Не вдалося перевірити PIN-код. Перевірте з'єднання із сервером.");
      }
    } finally {
      setIsChecking(false);
    }
  };

  const accentClass =
    requiredRole === "admin"
      ? "bg-violet-500 text-white hover:bg-violet-400"
      : "bg-sky-500 text-slate-950 hover:bg-sky-400";
  const iconClass =
    requiredRole === "admin"
      ? "bg-violet-500/15 text-violet-300 ring-violet-500/30"
      : "bg-sky-500/15 text-sky-300 ring-sky-500/30";

  return (
    <div className="mx-auto max-w-md rounded-2xl border border-slate-800 bg-slate-900 p-6 shadow-xl">
      <div className="mb-5 flex items-center gap-3">
        <div className={`flex h-12 w-12 items-center justify-center rounded-xl ring-1 ${iconClass}`}>
          <Lock className="h-6 w-6" />
        </div>
        <div>
          <h2 className="text-lg font-semibold text-white">{title}</h2>
          <p className="text-xs text-slate-400">{subtitle}</p>
        </div>
      </div>

      {errorMessage && (
        <div className="mb-4 flex items-start gap-2 rounded-xl border border-rose-500/40 bg-rose-500/10 px-3.5 py-2.5 text-sm text-rose-200">
          <ShieldAlert className="mt-0.5 h-4 w-4 shrink-0 text-rose-400" />
          <span>{errorMessage}</span>
        </div>
      )}

      <form onSubmit={(event) => void handleSubmit(event)} className="space-y-4">
        <div>
          <label className="mb-1.5 block text-xs font-medium text-slate-400">
            PIN-код доступу
          </label>
          <input
            type="password"
            inputMode="numeric"
            autoFocus
            autoComplete="off"
            value={pinInput}
            onChange={(event) => setPinInput(event.target.value)}
            placeholder="••••"
            className="w-full rounded-xl border border-slate-700 bg-slate-950 px-4 py-3 text-center font-mono text-2xl tracking-[0.4em] text-white placeholder-slate-600 focus:border-emerald-500 focus:outline-none"
          />
        </div>

        <button
          type="submit"
          disabled={isChecking}
          className={`w-full rounded-xl px-4 py-3 text-sm font-semibold transition disabled:opacity-50 ${accentClass}`}
        >
          {isChecking ? "Перевірка..." : "Увійти"}
        </button>
      </form>
    </div>
  );
}
