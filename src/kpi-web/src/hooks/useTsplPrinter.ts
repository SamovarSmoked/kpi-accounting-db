import { useCallback, useEffect, useState } from "react";
import { type AuthRole, kpiApi } from "../api/kpiApi";
import type { QrLabelTarget } from "../components/QrLabelModal";
import {
  buildTsplLabel,
  type LabelSizePreset,
  type PrinterTransport,
  tsplPrinterClient
} from "../utils/tsplPrinter";

interface UseTsplPrinterOptions {
  role: AuthRole;
  onAuthError: (error: unknown) => boolean;
  onMessage: (message: { tone: "ok" | "err"; text: string }) => void;
  setBusy: (busy: boolean) => void;
}

function readLocalFlag(key: string): boolean {
  try {
    return window.localStorage.getItem(key) === "true";
  } catch {
    return false;
  }
}

function readLocalText(key: string): string {
  try {
    return window.localStorage.getItem(key) ?? "";
  } catch {
    return "";
  }
}

function writeLocalText(key: string, value: string): void {
  try {
    window.localStorage.setItem(key, value);
  } catch {
    return;
  }
}

export function useTsplPrinter({
  role,
  onAuthError,
  onMessage,
  setBusy
}: UseTsplPrinterOptions) {
  const [labelSize, setLabelSize] = useState<LabelSizePreset>("30x20");
  const [autoPrintOnCreate, setAutoPrintOnCreate] = useState(true);
  const [serverRfcommSupported, setServerRfcommSupported] = useState(false);
  const [serverBtEnabled, setServerBtEnabled] = useState<boolean>(() =>
    readLocalFlag("kpi.serverBtEnabled")
  );
  const [serverBtMac, setServerBtMac] = useState<string>(() => readLocalText("kpi.serverBtMac"));
  const [printerState, setPrinterState] = useState<{
    transport: PrinterTransport;
    deviceName: string | null;
    connected: boolean;
  }>(() => tsplPrinterClient.getStatus());

  useEffect(() => {
    let cancelled = false;
    void kpiApi
      .getTsplPrinterStatus()
      .then((status) => {
        if (cancelled) {
          return;
        }
        setServerRfcommSupported(status.serverRfcommSupported);
        if (status.defaultBluetoothMac) {
          setServerBtMac((previous) => previous || status.defaultBluetoothMac);
        }
      })
      .catch(() => undefined);

    return () => {
      cancelled = true;
    };
  }, []);

  const updateServerBtEnabled = useCallback((checked: boolean) => {
    setServerBtEnabled(checked);
    writeLocalText("kpi.serverBtEnabled", String(checked));
  }, []);

  const updateServerBtMac = useCallback((value: string) => {
    setServerBtMac(value);
    writeLocalText("kpi.serverBtMac", value);
  }, []);

  const sendTsplServerBt = useCallback(
    async (tsplContent: string, labelName: string) => {
      const trimmedMac = serverBtMac.trim();
      if (trimmedMac.length < 12) {
        onMessage({ tone: "err", text: "Вкажіть MAC-адресу Bluetooth-принтера." });
        return;
      }
      const result = await kpiApi.printTsplViaServer(trimmedMac, tsplContent, role);
      onMessage({
        tone: "ok",
        text: `Надіслано через BT (${result.bluetoothMac}): ${labelName} (${result.bytesSent} байт).`
      });
    },
    [serverBtMac, role, onMessage]
  );

  const printTarget = useCallback(
    async (target: QrLabelTarget) => {
      const tspl = buildTsplLabel({
        title: target.title,
        subtitle: target.subtitle,
        qrPayload: target.qrPayload,
        size: labelSize
      });
      setBusy(true);
      try {
        if (serverRfcommSupported && serverBtEnabled && serverBtMac.trim().length >= 12) {
          await sendTsplServerBt(tspl, target.title);
        } else {
          await tsplPrinterClient.printRawTspl(tspl);
          onMessage({ tone: "ok", text: `Надруковано: ${target.title}` });
        }
      } catch (error) {
        if (!onAuthError(error)) {
          onMessage({
            tone: "err",
            text: error instanceof Error ? error.message : "Помилка друку TSPL."
          });
        }
      } finally {
        setBusy(false);
      }
    },
    [labelSize, serverRfcommSupported, serverBtEnabled, serverBtMac, sendTsplServerBt, onAuthError, onMessage, setBusy]
  );

  const testServerBt = useCallback(
    async (title: string, qrPayload: string) => {
      setBusy(true);
      try {
        const sample = buildTsplLabel({
          title,
          subtitle: "30x20 mm",
          qrPayload,
          size: labelSize
        });
        await sendTsplServerBt(sample, "Тестова етикетка");
      } catch (error) {
        if (!onAuthError(error)) {
          onMessage({
            tone: "err",
            text: error instanceof Error ? error.message : "Помилка тестового друку."
          });
        }
      } finally {
        setBusy(false);
      }
    },
    [labelSize, sendTsplServerBt, onAuthError, onMessage, setBusy]
  );

  const connectBle = useCallback(async () => {
    setBusy(true);
    try {
      await tsplPrinterClient.connectBluetooth();
      setPrinterState(tsplPrinterClient.getStatus());
      onMessage({ tone: "ok", text: "Web Bluetooth принтер підключено." });
    } catch (error) {
      onMessage({ tone: "err", text: error instanceof Error ? error.message : "Помилка BLE." });
    } finally {
      setBusy(false);
    }
  }, [onMessage, setBusy]);

  const connectSerial = useCallback(async () => {
    setBusy(true);
    try {
      await tsplPrinterClient.connectSerial();
      setPrinterState(tsplPrinterClient.getStatus());
      onMessage({ tone: "ok", text: "Serial / COM принтер підключено." });
    } catch (error) {
      onMessage({ tone: "err", text: error instanceof Error ? error.message : "Помилка Serial." });
    } finally {
      setBusy(false);
    }
  }, [onMessage, setBusy]);

  const disconnectPrinter = useCallback(async () => {
    await tsplPrinterClient.disconnect();
    setPrinterState(tsplPrinterClient.getStatus());
  }, []);

  const canAutoPrint =
    autoPrintOnCreate &&
    ((serverRfcommSupported && serverBtEnabled && serverBtMac.trim().length >= 12) ||
      printerState.connected);

  return {
    labelSize,
    setLabelSize,
    autoPrintOnCreate,
    setAutoPrintOnCreate,
    serverRfcommSupported,
    serverBtEnabled,
    serverBtMac,
    printerState,
    canAutoPrint,
    updateServerBtEnabled,
    updateServerBtMac,
    sendTsplServerBt,
    printTarget,
    testServerBt,
    connectBle,
    connectSerial,
    disconnectPrinter
  };
}
