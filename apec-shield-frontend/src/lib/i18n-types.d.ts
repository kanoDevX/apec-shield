import "i18next";

import type enAdmin from "@/locales/en/admin.json";
import type enAi from "@/locales/en/ai.json";
import type enAuth from "@/locales/en/auth.json";
import type enBank from "@/locales/en/bank.json";
import type enLegal from "@/locales/en/legal.json";
import type enNotifications from "@/locales/en/notifications.json";
import type enRecords from "@/locales/en/records.json";
import type enSessions from "@/locales/en/sessions.json";
import type enSettings from "@/locales/en/settings.json";
import type enCommon from "@/locales/en/common.json";
import type enErrors from "@/locales/en/errors.json";
import type enExam from "@/locales/en/exam.json";
import type enStudent from "@/locales/en/student.json";
import type enTeacher from "@/locales/en/teacher.json";

declare module "i18next" {
  interface CustomTypeOptions {
    defaultNS: "common";
    resources: {
      common: typeof enCommon;
      auth: typeof enAuth;
      admin: typeof enAdmin;
      teacher: typeof enTeacher;
      student: typeof enStudent;
      exam: typeof enExam;
      errors: typeof enErrors;
      ai: typeof enAi;
      bank: typeof enBank;
      sessions: typeof enSessions;
      records: typeof enRecords;
      notifications: typeof enNotifications;
      settings: typeof enSettings;
      legal: typeof enLegal;
    };
    returnNull: false;
  }
}
