import { Bluetooth, Download, Printer, RefreshCw, X } from "lucide-react";
import { QRCodeSVG } from "qrcode.react";
import {
  buildTsplLabel,
  downloadTsplFile,
  LABEL_SIZE_PRESETS,
  type LabelSizePreset
} from "../utils/tsplPrinter";

export interface QrLabelTarget {
  kind: "employee" | "pallet";
  id: number;
  title: string;
  subtitle: string;
  qrPayload: string;
  filename: string;
}

interface QrLabelModalProps {
  target: QrLabelTarget;
  labelSize: LabelSizePreset;
  printerConnected: boolean;
  serverBtEnabled?: boolean;
  serverBtMac?: string;
  isBusy: boolean;
  onClose: () => void;
  onPrintTspl: (tsplContent: string) => Promise<void>;
  onPrintServerBt?: (tsplContent: string) => Promise<void>;
  onRegenerate?: () => Promise<void>;
}

export function QrLabelModal({
  target,
  labelSize,
  printerConnected,
  serverBtEnabled = false,
  serverBtMac = "",
  isBusy,
  onClose,
  onPrintTspl,
  onPrintServerBt,
  onRegenerate
}: QrLabelModalProps) {
  const buildCurrentTspl = () =>
    buildTsplLabel({
      title: target.title,
      subtitle: target.subtitle,
      qrPayload: target.qrPayload,
      size: labelSize
    });

  const handleDownload = () => {
    downloadTsplFile(target.filename, buildCurrentTspl());
  };

  return (
    <div className="print-label-overlay fixed inset-0 z-50 flex items-center justify-center bg-slate-950/80 p-4 backdrop-blur-sm">
      <div className="print-label-sheet w-full max-w-md rounded-2xl border border-slate-700 bg-slate-900 p-6 shadow-2xl">
        <div className="no-print mb-4 flex items-center justify-between gap-3">
          <div>
            <div className="text-xs uppercase tracking-wider text-slate-400">
              {target.kind === "employee" ? "Персональний QR-бейдж" : "QR-етикетка палети"}
            </div>
            <h3 className="text-lg font-semibold text-white">{target.title}</h3>
          </div>
          <button
            type="button"
            onClick={onClose}
            className="rounded-lg p-1.5 text-slate-400 hover:bg-slate-800 hover:text-white"
          >
            <X className="h-5 w-5" />
          </button>
        </div>

        <div className="flex flex-col items-center rounded-2xl border border-slate-200 bg-white p-5 text-slate-950">
          <div className="text-center text-base font-bold leading-tight">{target.title}</div>
          <div className="mt-0.5 text-center text-xs font-medium text-slate-600">
            {target.subtitle}
          </div>
          <div className="my-4 rounded-lg bg-white p-2">
            <QRCodeSVG value={target.qrPayload} size={196} level="M" includeMargin={false} />
          </div>
          <div className="break-all text-center font-mono text-xs font-semibold text-slate-800">
            {target.qrPayload}
          </div>
          <div className="no-print mt-1 text-[11px] text-slate-500">
            Розмір TSPL: {LABEL_SIZE_PRESETS[labelSize].label}
          </div>
        </div>

        <div className="no-print mt-5 grid gap-2 sm:grid-cols-2">
          {onPrintServerBt && (
            <button
              type="button"
              disabled={isBusy || !serverBtEnabled || serverBtMac.trim().length < 12}
              onClick={() => void onPrintServerBt(buildCurrentTspl())}
              className="flex items-center justify-center gap-2 rounded-xl bg-emerald-500 px-3 py-2.5 text-sm font-semibold text-slate-950 hover:bg-emerald-400 disabled:cursor-not-allowed disabled:opacity-45 sm:col-span-2"
            >
              <Bluetooth className="h-4 w-4" />
              Друк BT (Сервер)
            </button>
          )}
          <button
            type="button"
            disabled={isBusy}
            onClick={() => void onPrintTspl(buildCurrentTspl())}
            className="flex items-center justify-center gap-2 rounded-xl border border-sky-500/40 bg-sky-500/15 px-3 py-2.5 text-sm font-semibold text-sky-200 hover:bg-sky-500/25 disabled:opacity-50"
          >
            <Printer className="h-4 w-4" />
            {printerConnected ? "Друк TSPL" : "Завантажити TSPL"}
          </button>
          <button
            type="button"
            disabled={isBusy}
            onClick={() => window.print()}
            className="flex items-center justify-center gap-2 rounded-xl border border-slate-700 bg-slate-800 px-3 py-2.5 text-sm font-semibold text-white hover:bg-slate-700 disabled:opacity-50"
          >
            <Printer className="h-4 w-4" />
            Друк (браузер)
          </button>
          <button
            type="button"
            disabled={isBusy}
            onClick={handleDownload}
            className="flex items-center justify-center gap-2 rounded-xl border border-slate-700 bg-slate-950 px-3 py-2.5 text-xs font-semibold text-slate-200 hover:bg-slate-800 disabled:opacity-50"
          >
            <Download className="h-4 w-4" />
            Завантажити .tspl
          </button>
          {onRegenerate && (
            <button
              type="button"
              disabled={isBusy}
              onClick={() => void onRegenerate()}
              className="flex items-center justify-center gap-2 rounded-xl border border-amber-500/40 bg-amber-500/15 px-3 py-2.5 text-xs font-semibold text-amber-300 hover:bg-amber-500/25 disabled:opacity-50"
            >
              <RefreshCw className="h-4 w-4" />
              Перевипустити QR
            </button>
          )}
        </div>
      </div>
    </div>
  );
}
