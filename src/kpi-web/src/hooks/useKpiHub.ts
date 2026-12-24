import { useEffect, useRef, useState } from "react";
import { HubConnectionBuilder, HubConnectionState, LogLevel } from "@microsoft/signalr";
import type { HubConnectionState as ConnectionStatus } from "../types/kpi";

export function useKpiHub(onDataChanged: () => void): ConnectionStatus {
  const [status, setStatus] = useState<ConnectionStatus>("disconnected");
  const callbackRef = useRef(onDataChanged);

  useEffect(() => {
    callbackRef.current = onDataChanged;
  }, [onDataChanged]);

  useEffect(() => {
    const connection = new HubConnectionBuilder()
      .withUrl("/hubs/kpi-board")
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build();

    const triggerRefresh = () => {
      callbackRef.current();
    };

    connection.on("ScanRecorded", triggerRefresh);
    connection.on("AuxiliaryUpdated", triggerRefresh);
    connection.on("ShiftSwitched", triggerRefresh);
    connection.on("FactoryUpdated", triggerRefresh);

    connection.onreconnecting(() => {
      setStatus("reconnecting");
    });

    connection.onreconnected(() => {
      setStatus("connected");
      triggerRefresh();
    });

    connection.onclose(() => {
      setStatus("disconnected");
    });

    let cancelled = false;

    const startConnection = async () => {
      try {
        await connection.start();
        if (!cancelled && connection.state === HubConnectionState.Connected) {
          setStatus("connected");
        }
      } catch {
        if (!cancelled) {
          setStatus("disconnected");
        }
      }
    };

    void startConnection();

    return () => {
      cancelled = true;
      void connection.stop();
    };
  }, []);

  return status;
}
