use std::rc::Rc;

fn append_number(text: &mut Vec<u16>, mut number: u32) {
    let mut buffer = [0u16; 10];
    let mut start = 10;
    loop {
        start -= 1;
        buffer[start] = (number % 10) as u16 + 48;
        number /= 10;
        if number == 0 { break; }
    }
    text.extend_from_slice(&buffer[start..]);
}

fn program() -> i32 {
    let mut text: Vec<u16> = Vec::with_capacity(16);
    let mut commas = 0i32;
    let mut sum = 0i32;
    for round in 0..20000i32 {
        text.clear();
        for i in 0..100i32 {
            append_number(&mut text, (round * i) as u32);
            text.push(44);
            text.extend_from_slice(&[97, 98]);
        }
        let line: Rc<[u16]> = text.as_slice().into();
        for i in 0..line.len() {
            if line[i] == 44 { commas += 1; }
        }
        sum = sum.wrapping_mul(31).wrapping_add(line.len() as i32);
    }
    if commas == 2000000 && sum != 0 { 42 } else { 1 }
}
