#![allow(unused, non_snake_case)]
fn main() {
    let mut a = vec![0; 3].into_boxed_slice();
    let r = &mut a[1];
    a = vec![0; 5].into_boxed_slice();
    *r = 1;
    std::process::exit(a.len() as i32);
}
