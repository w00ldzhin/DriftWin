use super::*;
use TextPatternRangeEndpoint_End as END;
use TextPatternRangeEndpoint_Start as START;
use windows::Win32::System::Ole::*;
use windows_sys::Win32::{Graphics::Gdi::ClientToScreen, UI::HiDpi::GetDpiForWindow};

fn legacy_geometry(first: Pos, origin: Pos, bounds: RECT, dpi: u32) -> bool {
    if dpi <= 96 || area(bounds, first).is_some() {
        return false;
    }
    let physical = |v: i32, o: i32| o + ((v - o) as f64 * dpi as f64 / 96.).round() as i32;
    area(
        bounds,
        (physical(first.0, origin.0), physical(first.1, origin.1)),
    )
    .is_some()
}

#[test]
fn detect_mixed_units_without_rescaling_modern_text() {
    let r = RECT {
        left: 138,
        top: 219,
        right: 880,
        bottom: 549,
    };
    assert!(legacy_geometry((128, 180), (100, 100), r, 144));
    assert!(!legacy_geometry((142, 221), (100, 100), r, 144));
    assert!(!legacy_geometry((128, 180), (100, 100), r, 96));
}

struct Boxes(*mut SAFEARRAY);
impl Drop for Boxes {
    fn drop(&mut self) {
        if !self.0.is_null() {
            unsafe {
                let _ = SafeArrayDestroy(self.0);
            }
        }
    }
}
impl Boxes {
    fn read(range: &IUIAutomationTextRange) -> Result<Vec<[f64; 4]>> {
        unsafe {
            let a = Self(range.GetBoundingRectangles()?);
            if a.0.is_null() || SafeArrayGetDim(a.0) != 1 || SafeArrayGetElemsize(a.0) != 8 {
                return Ok(vec![]);
            }
            let start = SafeArrayGetLBound(a.0, 1)?;
            let end = SafeArrayGetUBound(a.0, 1)?;
            let n = i64::from(end) - i64::from(start) + 1;
            if !(4..=4096).contains(&n) || n % 4 != 0 {
                return Ok(vec![]);
            }
            let mut rows = vec![[0f64; 4]; (n / 4) as usize];
            for (i, x) in rows.iter_mut().flatten().enumerate() {
                SafeArrayGetElement(a.0, &(start + i as i32), (x as *mut f64).cast())?;
            }
            Ok(rows)
        }
    }
}

// Older WPF providers mix physical element bounds with client-relative DIPs.
// Detect per press and keep a consistent mapping until release.
pub struct Mapping {
    origin: Pos,
    dpi: u32,
}
impl Mapping {
    pub fn detect(
        hwnd: HWND,
        el: &IUIAutomationElement,
        text: &IUIAutomationTextPattern,
    ) -> Option<Self> {
        unsafe {
            let dpi = GetDpiForWindow(hwnd);
            let mut pt = POINT::default();
            if dpi <= 96
                || el.CurrentClassName().ok()? != "TextBox"
                || el.CurrentFrameworkId().ok()? != "WPF"
                || ClientToScreen(hwnd, &mut pt) == 0
            {
                return None;
            }
            let origin = (pt.x, pt.y);
            let visible = text.GetVisibleRanges().ok()?.GetElement(0).ok()?;
            let first = *Boxes::read(&visible).ok()?.first()?;
            legacy_geometry(
                (first[0] as i32, first[1] as i32),
                origin,
                el.CurrentBoundingRectangle().ok()?,
                dpi,
            )
            .then_some(Self { origin, dpi })
        }
    }
    pub fn resolve(
        &self,
        text: &IUIAutomationTextPattern,
        pos: Position,
    ) -> Result<IUIAutomationTextRange> {
        unsafe {
            let dip = |v: i32, o: i32| o + ((v - o) as f64 * 96. / self.dpi as f64).round() as i32;
            let p = Position {
                x: dip(pos.x, self.origin.0),
                y: dip(pos.y, self.origin.1),
            };
            if let Ok(range) = text.RangeFromPoint(p) {
                return Ok(range);
            }
            // The provider validates physical bounds before using its DIP hit test.
            // Find a prefix ending at the desired insertion point without GetText.
            let visible = text.GetVisibleRanges()?.GetElement(0)?;
            let rows = Boxes::read(&visible)?;
            let y = f64::from(p.y);
            let row = rows
                .iter()
                .position(|b| y < b[1] + b[3])
                .unwrap_or(rows.len().saturating_sub(1));
            if rows.is_empty() {
                return text.RangeFromPoint(p);
            }
            let mut lo = 0;
            let mut hi = 4096;
            while lo + 1 < hi {
                let mid = (lo + hi) / 2;
                let prefix = visible.Clone()?;
                prefix.MoveEndpointByRange(END, &prefix, START)?;
                let moved = prefix.MoveEndpointByUnit(END, TextUnit_Character, mid)?;
                if moved < mid || prefix.CompareEndpoints(END, &visible, END)? > 0 {
                    hi = mid;
                    continue;
                }
                let rects = Boxes::read(&prefix)?;
                if rects.len() <= row
                    || (rects.len() == row + 1 && rects[row][0] + rects[row][2] <= f64::from(p.x))
                {
                    lo = mid;
                } else {
                    hi = mid;
                }
            }
            visible.MoveEndpointByRange(END, &visible, START)?;
            visible.MoveEndpointByUnit(END, TextUnit_Character, lo)?;
            visible.MoveEndpointByRange(START, &visible, END)?;
            Ok(visible)
        }
    }
}
