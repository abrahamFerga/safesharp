use std::rc::Rc;

type Text = Rc<[u16]>;

fn text(s: &str) -> Text { s.encode_utf16().collect::<Vec<u16>>().into() }

// The digits go into a buffer on the stack, and the text is created once with its final length.
fn digits(mut number: u32, buffer: &mut [u16; 10]) -> usize {
    let mut start = 10;
    loop {
        start -= 1;
        buffer[start] = (number % 10) as u16 + 48;
        number /= 10;
        if number == 0 { return start; }
    }
}

fn name(start: &Text, number: i32) -> Text {
    let mut buffer = [0u16; 10];
    let first = digits(number as u32, &mut buffer);
    start.iter().copied().chain(buffer[first..].iter().copied()).chain([47u16]).chain(start.iter().copied()).collect()
}

fn program() -> i32 {
    let mut start = text("a1");
    let mut last = text("");
    let mut sum = 0i32;
    let mut i = 0i32;
    while i < 3000000 {
        let name = name(&start, i);
        if name == last { return 1; }
        sum = sum.wrapping_mul(31).wrapping_add(name.len() as i32).wrapping_add(name[name.len() - 1] as i32);
        last = name;
        if i % 1000 == 0 {
            start = if start.len() < 9 { start.iter().copied().chain([98u16]).collect() } else { text(&format!("a{}", i % 7)) };
        }
        i += 1;
    }
    if sum == 0 { 1 } else { 42 }
}
