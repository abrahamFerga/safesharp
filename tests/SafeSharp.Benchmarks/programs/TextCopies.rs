use std::rc::Rc;

type Text = Rc<[u16]>;

fn text(s: &str) -> Text { s.encode_utf16().collect::<Vec<u16>>().into() }

// Takes its own shares, as the C# method does.
fn pick(a: Option<Text>, b: Option<Text>, first: bool) -> Option<Text> { if first { a } else { b } }

fn program() -> i32 {
    let mut names: Box<[Option<Text>]> = (0..1000).map(|i| Some(text(&format!("name{i}")))).collect();
    let mut other: Box<[Option<Text>]> = (0..1000).map(|i| Some(text(&format!("other{i}")))).collect();
    for round in 0..25000usize {
        for i in 0..names.len() {
            let name = names[i].clone();
            names[i] = pick(other[i].clone(), name.clone(), (i + round) % 3 == 0);
            other[i] = name;
        }
    }
    let mut sum = 0i32;
    for i in 0..names.len() {
        if let Some(name) = &names[i] { sum = sum.wrapping_mul(31).wrapping_add(name.len() as i32); }
    }
    if sum == 0 { 1 } else { 42 }
}
