import type { Tone } from "@/components/ui/Badge";

import type { AppealStatus } from "./api";

export const APPEAL_TONE: Record<AppealStatus, Tone> = { Open: "info", Accepted: "success", Rejected: "neutral" };
