import "./locales";

import { useQueryClient } from "@tanstack/react-query";
import { Activity, MonitorPlay, Pause, Play, Power, Users, UserX } from "lucide-react";
import { useState } from "react";
import { useTranslation } from "react-i18next";
import { Link, useParams } from "react-router";

import { Badge, StatusBadge } from "@/components/ui/Badge";
import { Button, buttonClasses } from "@/components/ui/Button";
import { ConfirmDialog } from "@/components/ui/Dialog";
import { Avatar, PageHeader } from "@/components/ui/Header";
import { IconButton } from "@/components/ui/IconButton";
import { Input } from "@/components/ui/Input";
import { EmptyState, ErrorState, Skeleton } from "@/components/ui/States";
import { useToast } from "@/components/ui/Toast";
import { useFormatDateTime } from "@/features/shared/hooks";
import { useTest } from "@/features/teacher/api";
import { describeError } from "@/lib/errors";

import {
  activeParticipants,
  type ExamSession,
  type SessionParticipant,
  sessionKeys,
  sessionsApi,
  useSession,
} from "./api";

type Action = "start" | "pause" | "resume" | "close";

/** `/teacher/tests/:testId/sessions/:sessionId`: lobby, "Start for everyone", then session controls. */
export function LobbyPage() {
  const { testId = "", sessionId = "" } = useParams();
  const { t } = useTranslation(["sessions", "common"]);
  const toast = useToast();
  const queryClient = useQueryClient();
  const session = useSession(testId, sessionId);
  const test = useTest(testId);
  const [confirm, setConfirm] = useState<Action | null>(null);
  const [pauseReason, setPauseReason] = useState("");
  const [kick, setKick] = useState<SessionParticipant | null>(null);

  if (session.isError) {
    return <ErrorState message={describeError(session.error).message} onRetry={() => void session.refetch()} />;
  }
  if (!session.data) {
    return (
      <div className="flex flex-col gap-4" aria-busy="true">
        <Skeleton className="h-10 w-1/2" />
        <Skeleton className="h-64" />
      </div>
    );
  }

  const s = session.data;
  const people = activeParticipants(s);
  const base = `/teacher/tests/${testId}`;

  const run = async (action: Action) => {
    try {
      if (action === "start") {
        const result = await sessionsApi.start(testId, sessionId);
        queryClient.setQueryData(sessionKeys.session(testId, sessionId), result.session);
        toast.show({
          title: t("sessions:lobby.started", { count: result.started }),
          description: result.skipped.length
            ? t("sessions:lobby.skipped", { count: result.skipped.length })
            : undefined,
          tone: result.skipped.length ? "warning" : "success",
        });
      } else {
        const next =
          action === "pause"
            ? await sessionsApi.pause(testId, sessionId, pauseReason.trim() || undefined)
            : await sessionsApi[action](testId, sessionId);
        queryClient.setQueryData(sessionKeys.session(testId, sessionId), next);
        toast.show({ title: t(`sessions:lobby.done.${action}`), tone: "success" });
      }
    } catch (e) {
      toast.show({ title: describeError(e).message, tone: "danger" });
    } finally {
      setConfirm(null);
      setPauseReason("");
    }
  };

  const removeStudent = async (p: SessionParticipant) => {
    try {
      await sessionsApi.kick(testId, sessionId, p.studentId);
      await session.refetch();
      toast.show({ title: t("sessions:lobby.kicked", { name: p.fullName }), tone: "success" });
    } catch (e) {
      toast.show({ title: describeError(e).message, tone: "danger" });
    } finally {
      setKick(null);
    }
  };

  return (
    <div className="flex flex-col gap-6">
      <PageHeader
        breadcrumbs={[{ label: test.data?.title ?? "…", to: `${base}/edit` }, { label: t("sessions:lobby.crumb") }]}
        title={s.room}
        description={t("sessions:lobby.description")}
        meta={<SessionStatus session={s} />}
        actions={
          <>
            <Link
              to={`${base}/sessions/${sessionId}/projector`}
              target="_blank"
              rel="noopener noreferrer"
              className={buttonClasses("secondary", "sm")}
            >
              <MonitorPlay className="size-4" aria-hidden="true" />
              {t("sessions:lobby.projector")}
            </Link>
            {s.status !== "Lobby" ? (
              <Link to={`${base}/live`} className={buttonClasses("secondary", "sm")}>
                <Activity className="size-4" aria-hidden="true" />
                {t("sessions:lobby.monitor")}
              </Link>
            ) : null}
          </>
        }
      />

      <section className="card flex flex-wrap items-center gap-3 p-4" aria-label={t("sessions:lobby.controls")}>
        <p className="mr-auto inline-flex items-center gap-2 text-lg font-semibold tabular-nums">
          <Users className="size-5 text-primary" aria-hidden="true" />
          {t("sessions:lobby.joined", { count: people.length })}
        </p>
        {s.status === "Lobby" ? (
          <Button
            leftIcon={<Play className="size-4" aria-hidden="true" />}
            disabled={!people.length}
            onClick={() => setConfirm("start")}
          >
            {t("sessions:lobby.startAll")}
          </Button>
        ) : null}
        {s.status === "Running" && !s.isPaused ? (
          <Button
            variant="secondary"
            leftIcon={<Pause className="size-4" aria-hidden="true" />}
            onClick={() => setConfirm("pause")}
          >
            {t("sessions:lobby.pauseAll")}
          </Button>
        ) : null}
        {s.status === "Running" && s.isPaused ? (
          <Button leftIcon={<Play className="size-4" aria-hidden="true" />} onClick={() => void run("resume")}>
            {t("sessions:lobby.resumeAll")}
          </Button>
        ) : null}
        {s.status !== "Closed" ? (
          <Button
            variant="danger"
            leftIcon={<Power className="size-4" aria-hidden="true" />}
            onClick={() => setConfirm("close")}
          >
            {t("sessions:lobby.close")}
          </Button>
        ) : null}
      </section>

      <ParticipantList session={s} onKick={setKick} />

      <ConfirmDialog
        open={confirm !== null && confirm !== "resume"}
        onClose={() => {
          setConfirm(null);
          setPauseReason("");
        }}
        onConfirm={() => (confirm ? run(confirm) : undefined)}
        tone={confirm === "close" ? "danger" : "primary"}
        title={confirm && confirm !== "resume" ? t(`sessions:lobby.confirm.${confirm}Title`) : ""}
        message={
          confirm === "start"
            ? t("sessions:lobby.confirm.startText", { count: people.length })
            : confirm && confirm !== "resume"
              ? t(`sessions:lobby.confirm.${confirm}Text`)
              : ""
        }
        confirmLabel={confirm && confirm !== "resume" ? t(`sessions:lobby.confirm.${confirm}Button`) : ""}
      >
        {confirm === "pause" ? (
          <Input
            label={t("sessions:lobby.confirm.pauseReasonLabel")}
            hint={t("sessions:lobby.confirm.pauseReasonHint")}
            optional
            maxLength={200}
            value={pauseReason}
            onChange={(e) => setPauseReason(e.target.value)}
          />
        ) : null}
      </ConfirmDialog>
      <ConfirmDialog
        open={!!kick}
        onClose={() => setKick(null)}
        onConfirm={() => (kick ? removeStudent(kick) : undefined)}
        tone="danger"
        title={t("sessions:lobby.kickTitle")}
        message={t("sessions:lobby.kickText", { name: kick?.fullName ?? "" })}
        confirmLabel={t("sessions:lobby.kick")}
      />
    </div>
  );
}

function SessionStatus({ session }: { session: ExamSession }) {
  const { t } = useTranslation("sessions");
  if (session.status === "Closed") return <Badge tone="neutral">{t("status.Closed")}</Badge>;
  if (session.isPaused)
    return (
      <Badge tone="warning" icon={Pause}>
        {t("status.Paused")}
      </Badge>
    );
  return (
    <Badge tone={session.status === "Running" ? "success" : "info"} dot>
      {t(`status.${session.status}`)}
    </Badge>
  );
}

function ParticipantList({ session, onKick }: { session: ExamSession; onKick: (p: SessionParticipant) => void }) {
  const { t } = useTranslation("sessions");
  const { time } = useFormatDateTime();
  const people = [...session.participants].sort((a, b) => a.joinedAt.localeCompare(b.joinedAt));

  if (!people.length) {
    return (
      <EmptyState icon={Users} title={t("lobby.emptyTitle")} description={t("lobby.emptyText")} className="card" />
    );
  }

  return (
    <ul className="card divide-y divide-line" aria-label={t("lobby.listLabel")} aria-live="polite">
      {people.map((p) => (
        <li
          key={p.studentId}
          className="flex animate-[rise-in_var(--duration-medium)_var(--ease-entrance)_both] items-center gap-3 px-4 py-3 motion-reduce:animate-none"
        >
          <Avatar name={p.fullName} size="sm" />
          <span className="flex min-w-0 flex-1 flex-col">
            <span className={p.kicked ? "font-medium text-muted line-through" : "font-medium"}>{p.fullName}</span>
            <span className="text-xs text-muted">
              {p.userName} · {t("lobby.joinedAt", { time: time(p.joinedAt) })}
            </span>
          </span>
          {p.kicked ? (
            <Badge tone="danger" icon={UserX}>
              {t("lobby.removed")}
            </Badge>
          ) : p.attemptStatus ? (
            <StatusBadge status={p.attemptStatus} />
          ) : (
            <Badge tone="success" dot>
              {t("lobby.waiting")}
            </Badge>
          )}
          {!p.kicked && session.status !== "Closed" && !p.attemptId ? (
            <IconButton
              size="sm"
              variant="danger"
              label={t("lobby.kickName", { name: p.fullName })}
              icon={<UserX className="size-4" aria-hidden="true" />}
              onClick={() => onKick(p)}
            />
          ) : null}
        </li>
      ))}
    </ul>
  );
}
