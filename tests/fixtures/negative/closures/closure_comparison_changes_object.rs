struct Boxed {
    value: i32,
}

fn main() {
    let mut list = vec![Boxed { value: 0 }, Boxed { value: 0 }];
    list.sort_by(|a, b| { a.value += 1; a.value.cmp(&b.value) });
}
