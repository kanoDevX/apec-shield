import "./locales";

import { useState } from "react";
import { useTranslation } from "react-i18next";
import { useNavigate } from "react-router";

import { Button } from "@/components/ui/Button";
import { RadioGroup, Switch } from "@/components/ui/Choice";
import { Modal } from "@/components/ui/Dialog";
import { Input } from "@/components/ui/Input";
import { NumberInput } from "@/components/ui/NumberInput";
import { describeError } from "@/lib/errors";

import { type LateJoinTimeMode, sessionsApi } from "./api";

/** Test page → "Start classroom session": room, late-join cutoff, time mode (ТЗ 10 §1). */
export function StartSessionDialog({ testId, onClose }: { testId: string; onClose: () => void }) {
  const { t } = useTranslation(["sessions", "common"]);
  const navigate = useNavigate();
  const [room, setRoom] = useState("");
  const [cutoff, setCutoff] = useState<number | null>(10);
  const [mode, setMode] = useState<LateJoinTimeMode>("FromSessionStart");
  const [required, setRequired] = useState(true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const valid = room.trim().length > 0 && cutoff !== null && cutoff >= 0 && cutoff <= 60;

  const create = async () => {
    if (!valid) return;
    setBusy(true);
    setError(null);
    try {
      const session = await sessionsApi.create(testId, {
        room: room.trim(),
        lateJoinCutoffMinutes: cutoff ?? 10,
        lateJoinTimeMode: mode,
        requireSession: required,
      });
      navigate(`/teacher/tests/${testId}/sessions/${session.id}`);
    } catch (e) {
      setError(describeError(e).message);
      setBusy(false);
    }
  };

  return (
    <Modal
      open
      onClose={onClose}
      dismissible={!busy}
      title={t("sessions:start.title")}
      description={t("sessions:start.description")}
      footer={
        <>
          <Button variant="secondary" onClick={onClose} disabled={busy}>
            {t("common:actions.cancel")}
          </Button>
          <Button onClick={() => void create()} loading={busy} disabled={!valid}>
            {t("sessions:start.submit")}
          </Button>
        </>
      }
    >
      <form
        className="flex flex-col gap-4"
        onSubmit={(e) => {
          e.preventDefault();
          void create();
        }}
      >
        <Input
          label={t("sessions:start.room")}
          hint={t("sessions:start.roomHint")}
          required
          maxLength={100}
          value={room}
          onChange={(e) => setRoom(e.target.value)}
        />
        <NumberInput
          label={t("sessions:start.cutoff")}
          hint={t("sessions:start.cutoffHint")}
          value={cutoff}
          onChange={setCutoff}
          min={0}
          max={60}
          step={5}
          unit={t("sessions:minutes")}
        />
        <RadioGroup<LateJoinTimeMode>
          legend={t("sessions:start.timeMode")}
          name="late-join-mode"
          value={mode}
          onChange={setMode}
          options={(["FromSessionStart", "FromOwnStart"] as const).map((m) => ({
            value: m,
            label: t(`sessions:start.mode.${m}`),
            description: t(`sessions:start.modeHint.${m}`),
          }))}
        />
        <Switch
          checked={required}
          onChange={setRequired}
          label={t("sessions:start.required")}
          description={t("sessions:start.requiredHint")}
        />
        {error ? (
          <p role="alert" className="text-sm text-danger">
            {error}
          </p>
        ) : null}
        <button type="submit" hidden />
      </form>
    </Modal>
  );
}
