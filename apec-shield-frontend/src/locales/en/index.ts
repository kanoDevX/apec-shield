import auth from "./auth.json";
import common from "./common.json";
import errors from "./errors.json";
import exam from "./exam.json";
import student from "./student.json";

/** Core texts of one language (loaded as its own chunk; see lib/i18n.ts). */
export default { common, auth, student, exam, errors };
