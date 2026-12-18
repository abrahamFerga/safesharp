#![allow(unused, non_snake_case)]
fn Run() -> i32 {
    let mut values = vec![0; 4].into_boxed_slice();
    let mut sum = 0;
    let mut i = 0;
    while i < values.len() as i32 {
        let slot = &mut values[i as usize];
        *slot = i * 3;
        sum = sum + values[i as usize];
        i = i + 1;
    }
    return sum;
}
fn main() { std::process::exit(Run()); }
