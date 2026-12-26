//! Read capabilities only. No hooks, device names, identifiers or input reports.
use std::{mem::size_of, ptr::null_mut};
use windows_sys::{
    Win32::{
        Devices::HumanInterfaceDevice::*,
        System::LibraryLoader::*,
        UI::{
            Controls::*,
            Input::{Pointer::GetPointerDevices, *},
        },
    },
    core::{s, w},
};
fn pointer_count() -> Option<usize> {
    let mut n = 0;
    // SAFETY: query size first, then pass a correctly sized typed slice. No retry on hotplug.
    unsafe {
        if GetPointerDevices(&mut n, null_mut()) == 0 {
            return None;
        }
        if n == 0 {
            return Some(0);
        }
        let mut p = vec![POINTER_DEVICE_INFO::default(); n as usize];
        if GetPointerDevices(&mut n, p.as_mut_ptr()) == 0 {
            return None;
        }
        Some(
            p.iter()
                .take(n as usize)
                .filter(|i| i.pointerDeviceType == POINTER_DEVICE_TYPE_TOUCH_PAD)
                .count(),
        )
    }
}
fn main() {
    // SAFETY: all structures owned in this scope. No pointers from the device are dereferenced.
    unsafe {
        let user = GetModuleHandleW(w!("user32.dll"));
        let before = pointer_count();
        if let Some(f) = GetProcAddress(user, s!("RegisterTouchpadCapableThread")) {
            let register: unsafe extern "system" fn(i32) -> i32 = std::mem::transmute(f);
            if register(1) != 0 {
                let during = pointer_count();
                let released = register(0);
                println!(
                    "pointer touchpads before={before:?} during={during:?} after={:?} released={released}",
                    pointer_count()
                );
            } else {
                println!("thread unavailable before={before:?}")
            }
        } else {
            println!("thread api missing")
        }
        let mut n = 0;
        let size = size_of::<RAWINPUTDEVICELIST>() as u32;
        assert_eq!(GetRawInputDeviceList(null_mut(), &mut n, size), 0);
        let mut devices = vec![RAWINPUTDEVICELIST::default(); n as usize];
        let got = GetRawInputDeviceList(devices.as_mut_ptr(), &mut n, size);
        assert_ne!(got, u32::MAX);
        let mut pads = 0;
        let mut failures = 0;
        for d in devices
            .iter()
            .take(got as usize)
            .filter(|d| d.dwType == RIM_TYPEHID)
        {
            let mut len = size_of::<RID_DEVICE_INFO>() as u32;
            let mut info = RID_DEVICE_INFO {
                cbSize: len,
                ..Default::default()
            };
            if GetRawInputDeviceInfoW(d.hDevice, RIDI_DEVICEINFO, (&raw mut info).cast(), &mut len)
                == u32::MAX
            {
                failures += 1;
                continue;
            }
            let hid = info.Anonymous.hid;
            if (hid.usUsagePage, hid.usUsage) != (13, 5) {
                continue;
            }
            pads += 1;
            let mut bytes = 0;
            assert_eq!(
                GetRawInputDeviceInfoW(d.hDevice, RIDI_PREPARSEDDATA, null_mut(), &mut bytes),
                0
            );
            assert!((1..1048576).contains(&bytes));
            let mut buf = vec![0u64; (bytes as usize).div_ceil(8)];
            assert_ne!(
                GetRawInputDeviceInfoW(
                    d.hDevice,
                    RIDI_PREPARSEDDATA,
                    buf.as_mut_ptr().cast(),
                    &mut bytes
                ),
                u32::MAX
            );
            let data = buf.as_ptr() as isize;
            let mut c = HIDP_CAPS::default();
            assert_eq!(HidP_GetCaps(data, &mut c), HIDP_STATUS_SUCCESS);
            let mut count = c.NumberInputValueCaps;
            let mut vals = vec![HIDP_VALUE_CAPS::default(); count as usize];
            if count > 0 {
                assert_eq!(
                    HidP_GetValueCaps(HidP_Input, vals.as_mut_ptr(), &mut count, data),
                    HIDP_STATUS_SUCCESS
                );
            }
            let fields = |page, usage| {
                vals.iter()
                    .take(count as usize)
                    .filter(|v| {
                        v.UsagePage == page
                            && if v.IsRange {
                                v.Anonymous.Range.UsageMin <= usage
                                    && v.Anonymous.Range.UsageMax >= usage
                            } else {
                                v.Anonymous.NotRange.Usage == usage
                            }
                    })
                    .count()
            };
            println!(
                "report_bytes={} input_values={} X={} Y={} contact_id={} contact_count={} scan_time={}",
                c.InputReportByteLength,
                count,
                fields(1, 48),
                fields(1, 49),
                fields(13, 81),
                fields(13, 84),
                fields(13, 86)
            );
        }
        println!("raw touchpads={pads} failed_queries={failures}");
    }
}
