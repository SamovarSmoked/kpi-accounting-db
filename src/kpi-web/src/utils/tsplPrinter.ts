export type LabelSizePreset = "58x40" | "50x30" | "40x30" | "30x20";

export type PrinterTransport = "none" | "ble" | "serial";

export interface LabelSizeConfig {
  label: string;
  widthMm: number;
  heightMm: number;
  qrCellWidth: number;
}

export const LABEL_SIZE_PRESETS: Record<LabelSizePreset, LabelSizeConfig> = {
  "58x40": { label: "58×40 мм", widthMm: 58, heightMm: 40, qrCellWidth: 5 },
  "50x30": { label: "50×30 мм", widthMm: 50, heightMm: 30, qrCellWidth: 4 },
  "40x30": { label: "40×30 мм", widthMm: 40, heightMm: 30, qrCellWidth: 4 },
  "30x20": { label: "30×20 мм", widthMm: 30, heightMm: 20, qrCellWidth: 4 }
};

export interface TsplLabelOptions {
  title: string;
  subtitle: string;
  qrPayload: string;
  size: LabelSizePreset;
}

const CYRILLIC_TO_LATIN_MAP: Record<string, string> = {
  а: "a", б: "b", в: "v", г: "h", ґ: "g", д: "d", е: "e", є: "ye",
  ж: "zh", з: "z", и: "y", і: "i", ї: "yi", й: "y", к: "k", л: "l",
  м: "m", н: "n", о: "o", п: "p", р: "r", с: "s", т: "t", у: "u",
  ф: "f", х: "kh", ц: "ts", ч: "ch", ш: "sh", щ: "shch", ь: "",
  ю: "yu", я: "ya", ы: "y", э: "e", ё: "yo", ъ: "",
  А: "A", Б: "B", В: "V", Г: "H", Ґ: "G", Д: "D", Е: "E", Є: "Ye",
  Ж: "Zh", З: "Z", И: "Y", І: "I", Ї: "Yi", Й: "Y", К: "K", Л: "L",
  М: "M", Н: "N", О: "O", П: "P", Р: "R", С: "S", Т: "T", У: "U",
  Ф: "F", Х: "Kh", Ц: "Ts", Ч: "Ch", Ш: "Sh", Щ: "Shch", Ь: "",
  Ю: "Yu", Я: "Ya", Ы: "Y", Э: "E", Ё: "Yo", Ъ: ""
};

export function transliterateForTspl(text: string): string {
  const mapped = Array.from(text)
    .map((character) => CYRILLIC_TO_LATIN_MAP[character] ?? character)
    .join("");
  return mapped.replace(/[^\x20-\x7E]/g, " ").replace(/"/g, "'").trim();
}

export function buildTsplLabel(options: TsplLabelOptions): string {
  const preset = LABEL_SIZE_PRESETS[options.size];
  const safeTitle = transliterateForTspl(options.title).slice(0, 26);
  const safeSubtitle = transliterateForTspl(options.subtitle).slice(0, 28);
  const safePayload = transliterateForTspl(options.qrPayload);

  if (preset.heightMm <= 25) {
    const compactTitle = safeTitle.slice(0, 18);
    const compactLines = [
      `SIZE ${preset.widthMm} mm, ${preset.heightMm} mm`,
      "GAP 2 mm, 0 mm",
      "DIRECTION 1",
      "REFERENCE 0,0",
      "CLS",
      `TEXT 12,6,"1",0,1,1,"${compactTitle}"`,
      `QRCODE 12,24,M,${preset.qrCellWidth},A,0,"${safePayload}"`,
      `TEXT 12,130,"1",0,1,1,"${safePayload.slice(0, 20)}"`,
      "PRINT 1,1",
      ""
    ];
    return compactLines.join("\r\n");
  }

  const dotsWidth = preset.widthMm * 8;
  const dotsHeight = preset.heightMm * 8;
  const qrEstimateDots = preset.qrCellWidth * 29;
  const qrX = Math.max(12, Math.floor((dotsWidth - qrEstimateDots) / 2));
  const qrY = Math.max(44, Math.floor((dotsHeight - qrEstimateDots) / 2) + 8);
  const payloadY = Math.min(dotsHeight - 28, qrY + qrEstimateDots + 8);

  const lines = [
    `SIZE ${preset.widthMm} mm, ${preset.heightMm} mm`,
    "GAP 2 mm, 0 mm",
    "DIRECTION 1",
    "REFERENCE 0,0",
    "CLS",
    `TEXT 16,12,"2",0,1,1,"${safeTitle}"`,
    `TEXT 16,36,"1",0,1,1,"${safeSubtitle}"`,
    `QRCODE ${qrX},${qrY},M,${preset.qrCellWidth},A,0,"${safePayload}"`,
    `TEXT 16,${payloadY},"1",0,1,1,"${safePayload.slice(0, 32)}"`,
    "PRINT 1,1",
    ""
  ];

  return lines.join("\r\n");
}

export function downloadTsplFile(filename: string, tsplContent: string): void {
  const blob = new Blob([tsplContent], { type: "text/plain;charset=utf-8" });
  const url = URL.createObjectURL(blob);
  const anchor = document.createElement("a");
  anchor.href = url;
  anchor.download = filename.endsWith(".tspl") ? filename : `${filename}.tspl`;
  document.body.appendChild(anchor);
  anchor.click();
  document.body.removeChild(anchor);
  URL.revokeObjectURL(url);
}

const PRINTER_GATT_SERVICES = [
  "000018f0-0000-1000-8000-00805f9b34fb",
  "0000ff00-0000-1000-8000-00805f9b34fb",
  "e7810a71-73ae-499d-8c15-faa9aef0c3f2",
  "49535343-fe7d-4ae5-8fa9-9fafd205e455",
  "0000ae30-0000-1000-8000-00805f9b34fb"
];

interface BluetoothCharacteristicLike {
  properties: {
    write: boolean;
    writeWithoutResponse: boolean;
  };
  writeValue: (value: BufferSource) => Promise<void>;
  writeValueWithoutResponse?: (value: BufferSource) => Promise<void>;
}

interface BluetoothServiceLike {
  getCharacteristics: () => Promise<BluetoothCharacteristicLike[]>;
}

interface BluetoothGattServerLike {
  connected: boolean;
  connect: () => Promise<BluetoothGattServerLike>;
  disconnect: () => void;
  getPrimaryServices: () => Promise<BluetoothServiceLike[]>;
}

interface BluetoothDeviceLike {
  name?: string;
  gatt?: BluetoothGattServerLike;
}

interface BluetoothApiLike {
  requestDevice: (options: {
    acceptAllDevices: boolean;
    optionalServices: string[];
  }) => Promise<BluetoothDeviceLike>;
}

interface SerialPortLike {
  open: (options: { baudRate: number }) => Promise<void>;
  close: () => Promise<void>;
  writable: WritableStream<Uint8Array> | null;
}

interface SerialApiLike {
  requestPort: () => Promise<SerialPortLike>;
}

interface NavigatorWithHardware extends Navigator {
  bluetooth?: BluetoothApiLike;
  serial?: SerialApiLike;
}

export class TsplPrinterClient {
  private bleDevice: BluetoothDeviceLike | null = null;
  private bleCharacteristic: BluetoothCharacteristicLike | null = null;
  private serialPort: SerialPortLike | null = null;
  private transport: PrinterTransport = "none";
  private deviceName: string | null = null;

  public getStatus(): { transport: PrinterTransport; deviceName: string | null; connected: boolean } {
    const bleReady = this.transport === "ble" && this.bleCharacteristic !== null && Boolean(this.bleDevice?.gatt?.connected);
    const serialReady = this.transport === "serial" && this.serialPort !== null;
    return {
      transport: bleReady || serialReady ? this.transport : "none",
      deviceName: bleReady || serialReady ? this.deviceName : null,
      connected: bleReady || serialReady
    };
  }

  public async connectBluetooth(): Promise<string> {
    const nav = navigator as NavigatorWithHardware;
    if (!nav.bluetooth) {
      throw new Error("Web Bluetooth недоступний у цьому браузері. Використовуйте Chrome або Edge (localhost / HTTPS).");
    }

    await this.disconnect();

    const device = await nav.bluetooth.requestDevice({
      acceptAllDevices: true,
      optionalServices: PRINTER_GATT_SERVICES
    });

    if (!device.gatt) {
      throw new Error("Обраний Bluetooth-пристрій не підтримує GATT.");
    }

    const server = await device.gatt.connect();
    const services = await server.getPrimaryServices();

    let foundCharacteristic: BluetoothCharacteristicLike | null = null;
    for (const service of services) {
      const characteristics = await service.getCharacteristics();
      const writable = characteristics.find(
        (characteristic) =>
          characteristic.properties.write || characteristic.properties.writeWithoutResponse
      );
      if (writable) {
        foundCharacteristic = writable;
        break;
      }
    }

    if (!foundCharacteristic) {
      server.disconnect();
      throw new Error("Не знайдено GATT-характеристики для запису TSPL команд.");
    }

    this.bleDevice = device;
    this.bleCharacteristic = foundCharacteristic;
    this.transport = "ble";
    this.deviceName = device.name?.trim() || "BLE TSPL принтер";
    return this.deviceName;
  }

  public async connectSerial(): Promise<string> {
    const nav = navigator as NavigatorWithHardware;
    if (!nav.serial) {
      throw new Error("Web Serial недоступний у цьому браузері. Використовуйте Chrome або Edge.");
    }

    await this.disconnect();

    const port = await nav.serial.requestPort();
    await port.open({ baudRate: 9600 });

    this.serialPort = port;
    this.transport = "serial";
    this.deviceName = "COM / Serial TSPL принтер";
    return this.deviceName;
  }

  public async printRawTspl(tsplContent: string): Promise<void> {
    const encoder = new TextEncoder();
    const bytes = encoder.encode(tsplContent);
    const status = this.getStatus();

    if (!status.connected) {
      throw new Error("TSPL-принтер не підключено.");
    }

    if (this.transport === "ble" && this.bleCharacteristic) {
      const chunkSize = 100;
      for (let offset = 0; offset < bytes.length; offset += chunkSize) {
        const chunk = bytes.slice(offset, offset + chunkSize);
        if (
          this.bleCharacteristic.properties.writeWithoutResponse &&
          this.bleCharacteristic.writeValueWithoutResponse
        ) {
          await this.bleCharacteristic.writeValueWithoutResponse(chunk);
        } else {
          await this.bleCharacteristic.writeValue(chunk);
        }
      }
      return;
    }

    if (this.transport === "serial" && this.serialPort?.writable) {
      const writer = this.serialPort.writable.getWriter();
      try {
        await writer.write(bytes);
      } finally {
        writer.releaseLock();
      }
      return;
    }

    throw new Error("Канал друку недоступний.");
  }

  public async disconnect(): Promise<void> {
    if (this.bleDevice?.gatt?.connected) {
      this.bleDevice.gatt.disconnect();
    }
    this.bleDevice = null;
    this.bleCharacteristic = null;

    if (this.serialPort) {
      try {
        await this.serialPort.close();
      } catch {
        this.serialPort = null;
      }
      this.serialPort = null;
    }

    this.transport = "none";
    this.deviceName = null;
  }
}

export const tsplPrinterClient = new TsplPrinterClient();
