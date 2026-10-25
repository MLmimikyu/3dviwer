
import math
import threading
import time
import tkinter as tk

import Quartz
import CoreFoundation

# ================= 설정 =================

MAX_SPEED = 500.0
# 초당 허용하는 상대 이동량. 낮출수록 천천히 따라감.

LOOP_HZ = 120
MAX_DT = 0.05

SYNTHETIC_TAG = 0x534D4F4F

# ================= 상태 =================

lock = threading.Lock()
tap_ready = threading.Event()

active = False
running = True

tap = None
tap_error = None

# 목표 이동량 중 아직 출력하지 않은 양
pending_x = 0.0
pending_y = 0.0

last_output_time = time.perf_counter()


# ================= 입력 이벤트 수집 =================

def mouse_callback(proxy, event_type, event, refcon):
    global pending_x, pending_y

    if event_type in (
        Quartz.kCGEventTapDisabledByTimeout,
        Quartz.kCGEventTapDisabledByUserInput,
    ):
        if tap is not None:
            Quartz.CGEventTapEnable(tap, True)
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

    with lock:
        if not active:
            return event

        dx = Quartz.CGEventGetIntegerValueField(
            event,
            Quartz.kCGMouseEventDeltaX,
        )
        dy = Quartz.CGEventGetIntegerValueField(
            event,
            Quartz.kCGMouseEventDeltaY,
        )

        pending_x += dx
        pending_y += dy

    # 원본 이동을 막고, 출력 루프에서 제한 속도로 재생
    return None


def start_event_tap():
    global tap, tap_error

    mask = (
        Quartz.CGEventMaskBit(Quartz.kCGEventMouseMoved)
        | Quartz.CGEventMaskBit(Quartz.kCGEventLeftMouseDragged)
        | Quartz.CGEventMaskBit(Quartz.kCGEventRightMouseDragged)
    )

    tap = Quartz.CGEventTapCreate(
        Quartz.kCGSessionEventTap,
        Quartz.kCGHeadInsertEventTap,
        Quartz.kCGEventTapOptionDefault,
        mask,
        mouse_callback,
        None,
    )

    if tap is None:
        tap_error = (
            "이벤트 탭 생성 실패. "
            "손쉬운 사용 및 입력 모니터링 권한을 확인하세요."
        )
        tap_ready.set()
        return

    source = Quartz.CFMachPortCreateRunLoopSource(
        None, tap, 0
    )

    if source is None:
        tap_error = "이벤트 루프 소스 생성 실패"
        tap_ready.set()
        return

    Quartz.CFRunLoopAddSource(
        CoreFoundation.CFRunLoopGetCurrent(),
        source,
        CoreFoundation.kCFRunLoopCommonModes,
    )

    Quartz.CGEventTapEnable(tap, True)
    tap_ready.set()
    CoreFoundation.CFRunLoopRun()


# ================= 제한 속도 출력 =================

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


def follow_loop():
    global pending_x, pending_y, last_output_time

    interval = 1.0 / LOOP_HZ

    while running:
        now = time.perf_counter()
        dt = min(now - last_output_time, MAX_DT)
        last_output_time = now

        with lock:
            if not active:
                pending_x = 0.0
                pending_y = 0.0
                out_x = 0
                out_y = 0
            else:
                # 이번 주기에 허용된 이동 거리
                max_step = MAX_SPEED * dt

                distance = math.hypot(
                    pending_x,
                    pending_y,
                )

                if distance <= 0 or max_step <= 0:
                    out_x = 0
                    out_y = 0
                else:
                    step = min(distance, max_step)
                    ratio = step / distance

                    raw_x = pending_x * ratio
                    raw_y = pending_y * ratio

                    # 정수 이벤트 필드에 맞춰 양을 분배
                    out_x = math.trunc(raw_x)
                    out_y = math.trunc(raw_y)

                    pending_x -= out_x
                    pending_y -= out_y

        if out_x != 0 or out_y != 0:
            emit_relative_motion(out_x, out_y)

        time.sleep(interval)


# ================= GUI =================

threading.Thread(
    target=start_event_tap,
    daemon=True,
).start()

threading.Thread(
    target=follow_loop,
    daemon=True,
).start()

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
    global active, pending_x, pending_y

    if not tap_ready.wait(timeout=2):
        status.config(text="이벤트 탭 초기화 시간 초과")
        return

    if tap_error or tap is None:
        status.config(text=tap_error or "이벤트 탭 오류")
        return

    with lock:
        pending_x = 0.0
        pending_y = 0.0
        active = True

    status.config(
        text=(
            "실행 중\n"
            f"최대 상대 이동량: {MAX_SPEED:.0f}/초"
        )
    )


def stop():
    global active, pending_x, pending_y

    with lock:
        active = False
        pending_x = 0.0
        pending_y = 0.0

    status.config(text="중지됨 — 원본 입력 전달")


def close():
    global running

    stop()
    running = False

    if tap is not None:
        Quartz.CGEventTapEnable(tap, False)

    root.destroy()


tk.Button(root, text="시작", command=start).pack(pady=4)
tk.Button(root, text="중지", command=stop).pack(pady=4)

root.protocol("WM_DELETE_WINDOW", close)
root.mainloop()

