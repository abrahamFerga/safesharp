#![allow(unused, non_snake_case)]
fn main() {
    let mut a = vec![0; 3].into_boxed_slice();
    let mut sum = 0;
    for x in a.iter() {
        a[0] = *x;
        sum += *x;
    }
    std::process::exit(sum);
}
