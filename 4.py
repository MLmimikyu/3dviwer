import math
import threading
import time
import tkinter as tk

import CoreFoundation
import Quartz

# 초당 허용하는 상대 이동량. 낮출수록 천천히 따라감.
MAX_SPEED = 500.0
LOOP_HZ = 120
MAX_DT = 0.05

SYNTHETIC_TAG = 0x534D4F4F


class MouseMotionLimiter:
    def __init__(self):
        self.lock = threading.Lock()
        self.tap_ready = threading.Event()
        self.active = False
        self.running = True
        self.tap = None
        self.tap_error = None
        self.pending_x = 0.0
        self.pending_y = 0.0
        self.last_output_time = time.perf_counter()

    def start_workers(self):
        threading.Thread(target=self.start_event_tap, daemon=True).start()
        threading.Thread(target=self.follow_loop, daemon=True).start()

    def activate(self):
        if not self.tap_ready.wait(timeout=2):
            return "이벤트 탭 초기화 시간 초과"

        if self.tap_error or self.tap is None:
            return self.tap_error or "이벤트 탭 오류"

        self.set_active(True)
        return f"실행 중\n최대 상대 이동량: {MAX_SPEED:.0f}/초"

    def set_active(self, active):
        with self.lock:
            self.pending_x = 0.0
            self.pending_y = 0.0
            self.active = active

    def close(self):
        self.set_active(False)
        self.running = False
        if self.tap is not None:
            Quartz.CGEventTapEnable(self.tap, False)

    def mouse_callback(self, proxy, event_type, event, refcon):
        if event_type in (
            Quartz.kCGEventTapDisabledByTimeout,
            Quartz.kCGEventTapDisabledByUserInput,
        ):
            if self.tap is not None:
                Quartz.CGEventTapEnable(self.tap, True)
            return event

        # 우리가 출력한 이벤트는 입력 대기열에 다시 넣지 않음
        tag = Quartz.CGEventGetIntegerValueField(
            event,
            Quartz.kCGEventSourceUserData,
        )

        if tag == SYNTHETIC_TAG:
            return event

        if event_type not in (
            Quartz.kCGEventMouseMoved,
            Quartz.kCGEventLeftMouseDragged,
            Quartz.kCGEventRightMouseDragged,
        ):
            return event

        with self.lock:
            if not self.active:
                return event

            dx = Quartz.CGEventGetIntegerValueField(
                event,
                Quartz.kCGMouseEventDeltaX,
            )
            dy = Quartz.CGEventGetIntegerValueField(
                event,
                Quartz.kCGMouseEventDeltaY,
            )

            self.pending_x += dx
            self.pending_y += dy

        # 원본 이동을 막고, 출력 루프에서 제한 속도로 재생
        return None

    def start_event_tap(self):
        mask = (
            Quartz.CGEventMaskBit(Quartz.kCGEventMouseMoved)
            | Quartz.CGEventMaskBit(Quartz.kCGEventLeftMouseDragged)
            | Quartz.CGEventMaskBit(Quartz.kCGEventRightMouseDragged)
        )

        # Keep the bound callback alive for the lifetime of the event tap.
        self.tap_callback = self.mouse_callback
        self.tap = Quartz.CGEventTapCreate(
            Quartz.kCGSessionEventTap,
            Quartz.kCGHeadInsertEventTap,
            Quartz.kCGEventTapOptionDefault,
            mask,
            self.tap_callback,
            None,
        )

        if self.tap is None:
            self.tap_error = (
                "이벤트 탭 생성 실패. "
                "손쉬운 사용 및 입력 모니터링 권한을 확인하세요."
            )
            self.tap_ready.set()
            return

        source = Quartz.CFMachPortCreateRunLoopSource(
            None, self.tap, 0
        )

        if source is None:
            self.tap_error = "이벤트 루프 소스 생성 실패"
            self.tap_ready.set()
            return

        Quartz.CFRunLoopAddSource(
            CoreFoundation.CFRunLoopGetCurrent(),
            source,
            CoreFoundation.kCFRunLoopCommonModes,
        )

        Quartz.CGEventTapEnable(self.tap, True)
        self.tap_ready.set()
        CoreFoundation.CFRunLoopRun()

    @staticmethod
    def emit_relative_motion(dx, dy):
        if dx == 0 and dy == 0:
            return

        current = Quartz.CGEventCreate(None)
        if current is None:
            return

        pos = Quartz.CGEventGetLocation(current)

        # 이벤트 위치는 현재 커서 위치로 두고,
        # 상대 이동량 필드에 제한된 이동량을 기록
        event = Quartz.CGEventCreateMouseEvent(
            None,
            Quartz.kCGEventMouseMoved,
            (pos.x, pos.y),
            Quartz.kCGMouseButtonLeft,
        )

        if event is None:
            return

        Quartz.CGEventSetIntegerValueField(
            event,
            Quartz.kCGMouseEventDeltaX,
            dx,
        )
        Quartz.CGEventSetIntegerValueField(
            event,
            Quartz.kCGMouseEventDeltaY,
            dy,
        )
        Quartz.CGEventSetIntegerValueField(
            event,
            Quartz.kCGEventSourceUserData,
            SYNTHETIC_TAG,
        )

        Quartz.CGEventPost(
            Quartz.kCGHIDEventTap,
            event,
        )

    def follow_loop(self):
        interval = 1.0 / LOOP_HZ

        while self.running:
            now = time.perf_counter()
            dt = min(now - self.last_output_time, MAX_DT)
            self.last_output_time = now

            with self.lock:
                if not self.active:
                    self.pending_x = 0.0
                    self.pending_y = 0.0
                    out_x = 0
                    out_y = 0
                else:
                    # 이번 주기에 허용된 이동 거리
                    max_step = MAX_SPEED * dt

                    distance = math.hypot(
                        self.pending_x,
                        self.pending_y,
                    )

                    if distance <= 0 or max_step <= 0:
                        out_x = 0
                        out_y = 0
                    else:
                        step = min(distance, max_step)
                        ratio = step / distance

                        raw_x = self.pending_x * ratio
                        raw_y = self.pending_y * ratio

                        # 정수 이벤트 필드에 맞춰 양을 분배
                        out_x = math.trunc(raw_x)
                        out_y = math.trunc(raw_y)

                        self.pending_x -= out_x
                        self.pending_y -= out_y

            if out_x != 0 or out_y != 0:
                self.emit_relative_motion(out_x, out_y)

            time.sleep(interval)


def main():
    limiter = MouseMotionLimiter()
    limiter.start_workers()

    root = tk.Tk()
    root.title("Mouse Motion Rate Limiter")
    root.geometry("380x200")
    root.attributes("-topmost", True)

    status = tk.Label(
        root,
        text="시작을 누르면 제한 속도 추종이 활성화됩니다.",
        justify="center",
    )
    status.pack(expand=True)

    def start():
        status.config(text=limiter.activate())

    def stop():
        limiter.set_active(False)
        status.config(text="중지됨 — 원본 입력 전달")

    def close():
        limiter.close()
        root.destroy()

    tk.Button(root, text="시작", command=start).pack(pady=4)
    tk.Button(root, text="중지", command=stop).pack(pady=4)
    root.protocol("WM_DELETE_WINDOW", close)
    root.mainloop()


if __name__ == "__main__":
    main()
