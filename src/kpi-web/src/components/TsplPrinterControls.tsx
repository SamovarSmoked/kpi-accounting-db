import { Bluetooth, Printer, Usb, X } from "lucide-react";
import {
  LABEL_SIZE_PRESETS,
  type LabelSizePreset,
  type PrinterTransport
} from "../utils/tsplPrinter";

interface TsplPrinterControlsProps {
  labelSize: LabelSizePreset;
  onChangeLabelSize: (size: LabelSizePreset) => void;
  autoPrintOnCreate: boolean;
  onChangeAutoPrint: (checked: boolean) => void;
  serverRfcommSupported: boolean;
  serverBtEnabled: boolean;
  onChangeServerBtEnabled: (checked: boolean) => void;
  serverBtMac: string;
  onChangeServerBtMac: (value: string) => void;
  printerState: {
    transport: PrinterTransport;
    deviceName: string | null;
    connected: boolean;
  };
  isBusy: boolean;
  onTestServerBt: () => void;
  onConnectBle: () => void;
  onConnectSerial: () => void;
  onDisconnectPrinter: () => void;
}

export function TsplPrinterControls({
  labelSize,
  onChangeLabelSize,
  autoPrintOnCreate,
  onChangeAutoPrint,
  serverRfcommSupported,
  serverBtEnabled,
  onChangeServerBtEnabled,
  serverBtMac,
  onChangeServerBtMac,
  printerState,
  isBusy,
  onTestServerBt,
  onConnectBle,
  onConnectSerial,
  onDisconnectPrinter
}: TsplPrinterControlsProps) {
  return (
    <div className="space-y-3 rounded-xl border border-slate-800 bg-slate-950/70 p-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="flex items-center gap-2 text-sm font-semibold text-white">
          <Printer className="h-4 w-4 text-emerald-400" />
          <span>Принтер етикеток TSPL2</span>
        </div>

        <div className="flex flex-wrap items-center gap-2 text-xs">
          <label className="flex items-center gap-1.5 text-slate-300">
            <span>Розмір:</span>
            <select
              value={labelSize}
              onChange={(event) => onChangeLabelSize(event.target.value as LabelSizePreset)}
              className="rounded-lg border border-slate-700 bg-slate-900 px-2.5 py-1.5 text-xs text-white focus:border-emerald-500 focus:outline-none"
            >
              {(Object.keys(LABEL_SIZE_PRESETS) as LabelSizePreset[]).map((presetKey) => (
                <option key={presetKey} value={presetKey}>
                  {LABEL_SIZE_PRESETS[presetKey].label}
                </option>
              ))}
            </select>
          </label>

          <label className="flex items-center gap-1.5 text-slate-300">
            <input
              type="checkbox"
              checked={autoPrintOnCreate}
              onChange={(event) => onChangeAutoPrint(event.target.checked)}
              className="rounded border-slate-600 bg-slate-900 text-emerald-500"
            />
            Автодрук при створенні
          </label>
        </div>
      </div>

      {serverRfcommSupported && (
        <div className="flex flex-wrap items-center gap-2 rounded-lg border border-emerald-500/25 bg-emerald-500/5 px-3 py-2 text-xs">
          <label className="flex items-center gap-1.5 font-medium text-emerald-300">
            <input
              type="checkbox"
              checked={serverBtEnabled}
              onChange={(event) => onChangeServerBtEnabled(event.target.checked)}
              className="rounded border-emerald-500/40 bg-slate-950 text-emerald-500"
            />
            <Bluetooth className="h-3.5 w-3.5" />
            Windows Bluetooth (Сервер)
          </label>
          <input
            type="text"
            value={serverBtMac}
            onChange={(event) => onChangeServerBtMac(event.target.value)}
            placeholder="66:32:03:25:46:FC"
            className="w-44 rounded-lg border border-slate-700 bg-slate-950 px-2.5 py-1 font-mono text-xs text-white placeholder-slate-500 focus:border-emerald-500 focus:outline-none"
          />
          <button
            type="button"
            disabled={isBusy || serverBtMac.trim().length < 12}
            onClick={onTestServerBt}
            className="rounded-lg bg-emerald-500/20 px-2.5 py-1 font-semibold text-emerald-200 hover:bg-emerald-500/30 disabled:opacity-45"
          >
            Тест друку
          </button>
        </div>
      )}

      <div className="flex flex-wrap items-center gap-2 text-xs">
        <button
          type="button"
          disabled={isBusy}
          onClick={onConnectBle}
          className="flex items-center gap-1.5 rounded-lg border border-slate-700 bg-slate-900 px-3 py-1.5 text-slate-200 hover:bg-slate-800 disabled:opacity-50"
        >
          <Bluetooth className="h-3.5 w-3.5 text-sky-400" />
          Web Bluetooth
        </button>
        <button
          type="button"
          disabled={isBusy}
          onClick={onConnectSerial}
          className="flex items-center gap-1.5 rounded-lg border border-slate-700 bg-slate-900 px-3 py-1.5 text-slate-200 hover:bg-slate-800 disabled:opacity-50"
        >
          <Usb className="h-3.5 w-3.5 text-amber-400" />
          USB / COM Serial
        </button>
        {printerState.connected && (
          <button
            type="button"
            onClick={onDisconnectPrinter}
            className="flex items-center gap-1 rounded-lg border border-emerald-500/40 bg-emerald-500/10 px-2.5 py-1.5 text-emerald-300"
          >
            <span>{printerState.deviceName ?? "Підключено"}</span>
            <X className="h-3.5 w-3.5" />
          </button>
        )}
      </div>
    </div>
  );
}
