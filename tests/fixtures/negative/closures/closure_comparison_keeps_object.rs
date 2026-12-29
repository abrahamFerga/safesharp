struct Boxed {
    value: i32,
}

fn main() {
    let mut list = vec![Boxed { value: 0 }, Boxed { value: 0 }];
    let mut kept: Vec<Boxed> = Vec::new();
    list.sort_by(|a, b| { kept.push(*a); a.value.cmp(&b.value) });
}
