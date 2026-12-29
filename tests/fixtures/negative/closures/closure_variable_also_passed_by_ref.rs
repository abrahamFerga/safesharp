fn both(mut f: impl FnMut(), n: &mut i32) {
    *n = 5;
    f();
}

fn main() {
    let mut n = 1;
    both(|| n += 1, &mut n);
}
