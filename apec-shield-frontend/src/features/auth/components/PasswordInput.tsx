import { Eye, EyeOff } from "lucide-react";
import { useState, type KeyboardEvent } from "react";
import { useTranslation } from "react-i18next";

import { IconButton } from "@/components/ui/IconButton";
import { Input, type InputProps } from "@/components/ui/Input";

/** Password field with show/hide and a Caps Lock warning. */
export function PasswordInput({ hint, onKeyUp, onKeyDown, ...props }: Omit<InputProps, "type" | "rightSlot">) {
  const { t } = useTranslation("auth");
  const [visible, setVisible] = useState(false);
  const [capsLock, setCapsLock] = useState(false);

  const checkCaps = (event: KeyboardEvent<HTMLInputElement>) => {
    setCapsLock(event.getModifierState?.("CapsLock") ?? false);
  };

  return (
    <Input
      {...props}
      type={visible ? "text" : "password"}
      spellCheck={false}
      autoCapitalize="none"
      onKeyDown={(event) => {
        checkCaps(event);
        onKeyDown?.(event);
      }}
      onKeyUp={(event) => {
        checkCaps(event);
        onKeyUp?.(event);
      }}
      onBlur={(event) => {
        setCapsLock(false);
        props.onBlur?.(event);
      }}
      hint={
        capsLock ? (
          <span className="font-medium text-warning" role="status">
            {t("login.capsLock")}
          </span>
        ) : (
          hint
        )
      }
      rightSlot={
        <IconButton
          label={visible ? t("login.hidePassword") : t("login.showPassword")}
          icon={visible ? <EyeOff /> : <Eye />}
          size="sm"
          variant="ghost"
          aria-pressed={visible}
          onClick={() => setVisible((v) => !v)}
        />
      }
    />
  );
}
